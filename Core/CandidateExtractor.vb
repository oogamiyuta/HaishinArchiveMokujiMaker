' チャプター候補の抽出(目安であり、最終判断は手動編集で行う)。
' - 文字起こし: 発言の間隔(無音・話題転換の目安)と転換キーワードでスコア付け
' - チャット: 30秒バケットのコメント集中(盛り上がりの目安)でスコア付け
' - 先頭には必ず 0:00 候補を置く(YouTubeチャプターの開始要件)
Public Module CandidateExtractor

    Private ReadOnly TopicKeywords As String() = {
        "それでは", "さて", "次に", "続いて", "今日は", "始め", "はじめ",
        "コーナー", "質問", "まとめ", "最後に", "終わり", "おわり",
        "休憩", "再開", "ゲーム", "プレイ", "歌", "雑談", "告知", "お知らせ"}

    Public Function Extract(entries As List(Of TimelineEntry),
                            options As ExtractOptions) As List(Of ChapterCandidate)
        If options Is Nothing Then options = New ExtractOptions()
        Dim result As New List(Of ChapterCandidate)
        If entries Is Nothing OrElse entries.Count = 0 Then Return result

        Dim sorted = entries.OrderBy(Function(e) e.Seconds).ToList()
        Dim kind = sorted(0).Kind

        ' 0:00 開始候補
        result.Add(New ChapterCandidate With {
            .Seconds = 0,
            .Title = If(kind = SourceKind.Chat, "配信開始", MakeTitle(sorted(0).Text, "配信開始")),
            .Score = 100, .Reason = "開始(0:00必須)", .Selected = True})

        If kind = SourceKind.Chat Then
            result.AddRange(ExtractChatSpikes(sorted, options))
        Else
            result.AddRange(ExtractTranscriptTurns(sorted, options))
        End If

        Return ThinOut(result, options)
    End Function

    Private Function ExtractTranscriptTurns(entries As List(Of TimelineEntry),
                                            options As ExtractOptions) As List(Of ChapterCandidate)
        Dim result As New List(Of ChapterCandidate)
        For i As Integer = 1 To entries.Count - 1
            Dim prev = entries(i - 1)
            Dim cur = entries(i)
            Dim prevEnd = If(prev.EndSeconds > prev.Seconds, prev.EndSeconds, prev.Seconds)
            Dim gap = cur.Seconds - prevEnd
            Dim score As Double = 0
            Dim reasons As New List(Of String)

            If gap >= options.GapThresholdSeconds Then
                score += Math.Min(60.0, gap * 2.0) * options.GapWeight
                reasons.Add($"間隔{Math.Round(gap)}秒(話題転換の目安)")
            End If
            Dim kw = TopicKeywords.FirstOrDefault(Function(k) cur.Text.Contains(k))
            If kw IsNot Nothing Then
                score += 40.0 * options.KeywordWeight
                reasons.Add($"転換ワード「{kw}」")
            End If
            If score >= 30.0 AndAlso cur.Seconds >= 10 Then
                result.Add(New ChapterCandidate With {
                    .Seconds = Math.Floor(cur.Seconds),
                    .Title = MakeTitle(cur.Text, "話題転換"),
                    .Score = Math.Round(score, 1),
                    .Reason = String.Join(" / ", reasons),
                    .Selected = True})
            End If
        Next
        Return result
    End Function

    Private Function ExtractChatSpikes(entries As List(Of TimelineEntry),
                                       options As ExtractOptions) As List(Of ChapterCandidate)
        Dim result As New List(Of ChapterCandidate)
        Const Bucket As Double = 30.0
        Dim buckets As New Dictionary(Of Integer, List(Of TimelineEntry))
        For Each e In entries
            Dim key = CInt(Math.Floor(e.Seconds / Bucket))
            If Not buckets.ContainsKey(key) Then buckets(key) = New List(Of TimelineEntry)
            buckets(key).Add(e)
        Next
        If buckets.Count = 0 Then Return result

        Dim counts = buckets.Values.Select(Function(v) CDbl(v.Count)).ToList()
        Dim mean = counts.Average()
        Dim variance = counts.Average(Function(c) (c - mean) * (c - mean))
        Dim sd = Math.Sqrt(variance)
        Dim threshold = Math.Max(Math.Max(mean + sd, mean * 1.8), 5.0)

        For Each kv In buckets.OrderBy(Function(x) x.Key)
            Dim count = kv.Value.Count
            If count < threshold Then Continue For
            Dim startSec = kv.Key * Bucket
            If startSec < 10 Then Continue For
            Dim excitement = kv.Value.Where(
                Function(e) e.Text.Contains("w") OrElse e.Text.Contains("草") OrElse
                            e.Text.Contains("!") OrElse e.Text.Contains("！") OrElse
                            e.Text.Contains("888")).Count()
            Dim score = (count - mean) * 5.0 * options.ChatSpikeWeight + excitement * 2.0
            Dim sample = kv.Value.OrderByDescending(Function(e) e.Text.Length).First().Text
            result.Add(New ChapterCandidate With {
                .Seconds = startSec,
                .Title = "盛り上がり: " & MakeTitle(sample, "コメント集中"),
                .Score = Math.Round(score, 1),
                .Reason = $"30秒間にコメント{count}件(平均{mean:0.0}件、盛り上がりの目安)",
                .Selected = True})
        Next
        Return result
    End Function

    ' 近すぎる候補を間引き、件数上限までスコア順に残す(0:00は常に残す)
    Public Function ThinOut(candidates As List(Of ChapterCandidate),
                            options As ExtractOptions) As List(Of ChapterCandidate)
        If options Is Nothing Then options = New ExtractOptions()
        Dim sorted = candidates.OrderByDescending(Function(c) c.Score).ToList()
        Dim kept As New List(Of ChapterCandidate)
        For Each c In sorted
            If kept.Count >= Math.Max(3, options.MaxCandidates) Then Exit For
            Dim tooClose = kept.Any(Function(k) Math.Abs(k.Seconds - c.Seconds) < options.MinIntervalSeconds)
            If Not tooClose Then kept.Add(c)
        Next
        ' 0:00が間引きで消えた場合は戻す
        If Not kept.Any(Function(c) c.Seconds = 0) Then
            Dim zero = candidates.FirstOrDefault(Function(c) c.Seconds = 0)
            If zero IsNot Nothing Then kept.Add(zero)
        End If
        Return kept.OrderBy(Function(c) c.Seconds).ToList()
    End Function

    Public Function MakeTitle(text As String, fallback As String) As String
        Dim t = If(text, "").Trim()
        t = t.Replace(vbCr, " ").Replace(vbLf, " ")
        While t.Contains("  ")
            t = t.Replace("  ", " ")
        End While
        If t = "" Then Return fallback
        Const MaxLen As Integer = 24
        If t.Length > MaxLen Then t = t.Substring(0, MaxLen) & "…"
        Return t
    End Function
End Module
