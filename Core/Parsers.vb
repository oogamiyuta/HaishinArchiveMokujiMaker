Imports System.Text.RegularExpressions

' 入力パーサー。対応形式:
' - SRT字幕(00:01:23,456 --> 00:01:25,000)
' - WebVTT(WEBVTT / 00:01:23.456 --> ...)
' - 時刻付きテキスト文字起こし("[1:23] 発言" / "1:23:45 発言")
' - チャットログ("1:23:45 名前: コメント" / "[1:23:45] 名前: コメント" 等)
' 元ファイルは読み取りのみで、変更しない。
Public Module Parsers

    Private ReadOnly CueTimeRegex As New Regex(
        "(?<start>\d{1,2}:\d{2}:\d{2}[,.]\d{1,3}|\d{1,2}:\d{2}[,.]\d{1,3})\s*-->\s*(?<end>\d{1,2}:\d{2}:\d{2}[,.]\d{1,3}|\d{1,2}:\d{2}[,.]\d{1,3})",
        RegexOptions.Compiled)

    Private ReadOnly LineTimeRegex As New Regex(
        "^\s*[\[(]?(?<time>\d{1,3}:\d{2}(?::\d{2})?)[\])]?\s+(?<rest>.+)$",
        RegexOptions.Compiled)

    Private ReadOnly TagRegex As New Regex("<[^>]+>", RegexOptions.Compiled)

    ' 拡張子と内容から形式を自動判定して読み込む
    Public Function ParseAuto(fileName As String, content As String) As List(Of TimelineEntry)
        Dim ext = IO.Path.GetExtension(If(fileName, "")).ToLowerInvariant()
        Dim text = If(content, "")
        If ext = ".srt" OrElse (ext <> ".vtt" AndAlso text.Contains("-->") AndAlso
                                Not text.TrimStart().StartsWith("WEBVTT", StringComparison.OrdinalIgnoreCase)) Then
            Return ParseCues(text)
        End If
        If ext = ".vtt" OrElse text.TrimStart().StartsWith("WEBVTT", StringComparison.OrdinalIgnoreCase) Then
            Return ParseCues(text)
        End If
        Return ParseTimestampLines(text)
    End Function

    ' SRT / VTT 共通のキュー読み込み
    Public Function ParseCues(content As String) As List(Of TimelineEntry)
        Dim result As New List(Of TimelineEntry)
        Dim lines = NormalizeLines(content)
        Dim i As Integer = 0
        While i < lines.Length
            Dim m = CueTimeRegex.Match(lines(i))
            If m.Success Then
                Dim startSec As Double, endSec As Double
                TimeUtil.TryParseTimestamp(m.Groups("start").Value, startSec)
                TimeUtil.TryParseTimestamp(m.Groups("end").Value, endSec)
                Dim body As New List(Of String)
                i += 1
                While i < lines.Length AndAlso lines(i).Trim() <> "" AndAlso
                      Not CueTimeRegex.IsMatch(lines(i))
                    Dim line = TagRegex.Replace(lines(i), "").Trim()
                    If line <> "" AndAlso Not IsCueIndex(line) Then body.Add(line)
                    i += 1
                End While
                Dim joined = String.Join(" ", body).Trim()
                If joined <> "" Then
                    result.Add(New TimelineEntry With {
                        .Seconds = startSec, .EndSeconds = endSec,
                        .Text = joined, .Kind = SourceKind.Transcript})
                End If
            Else
                i += 1
            End If
        End While
        Return SortEntries(result)
    End Function

    ' 時刻付きテキスト行(文字起こし / チャットログ)
    ' チャット判定: "名前: コメント" 形式が全体の3割以上ならチャットとして扱う
    Public Function ParseTimestampLines(content As String) As List(Of TimelineEntry)
        Dim raw As New List(Of Tuple(Of Double, String))
        For Each line In NormalizeLines(content)
            Dim m = LineTimeRegex.Match(line)
            If Not m.Success Then Continue For
            Dim sec As Double
            If Not TimeUtil.TryParseTimestamp(m.Groups("time").Value, sec) Then Continue For
            raw.Add(Tuple.Create(sec, m.Groups("rest").Value.Trim()))
        Next

        Dim chatLike = raw.Where(Function(r) LooksLikeChat(r.Item2)).Count()
        Dim isChat = raw.Count > 0 AndAlso chatLike >= Math.Max(1, raw.Count * 3 \ 10)

        Dim result As New List(Of TimelineEntry)
        For Each r In raw
            Dim speaker = ""
            Dim text = r.Item2
            If isChat Then
                Dim idx = text.IndexOf(":"c)
                Dim idxFull = text.IndexOf("："c)
                If idx < 0 OrElse (idxFull >= 0 AndAlso idxFull < idx) Then idx = idxFull
                If idx > 0 AndAlso idx <= 40 Then
                    speaker = text.Substring(0, idx).Trim()
                    text = text.Substring(idx + 1).Trim()
                End If
            End If
            If text = "" Then Continue For
            result.Add(New TimelineEntry With {
                .Seconds = r.Item1, .EndSeconds = r.Item1,
                .Text = text, .Speaker = speaker,
                .Kind = If(isChat, SourceKind.Chat, SourceKind.Transcript)})
        Next
        Return SortEntries(result)
    End Function

    Private Function LooksLikeChat(rest As String) As Boolean
        Dim idx = rest.IndexOf(":"c)
        Dim idxFull = rest.IndexOf("："c)
        If idx < 0 OrElse (idxFull >= 0 AndAlso idxFull < idx) Then idx = idxFull
        Return idx > 0 AndAlso idx <= 40 AndAlso Not rest.Substring(0, idx).Contains(" ")
    End Function

    Private Function IsCueIndex(line As String) As Boolean
        Dim n As Integer
        Return Integer.TryParse(line.Trim(), n)
    End Function

    Private Function NormalizeLines(content As String) As String()
        Return If(content, "").Replace(vbCrLf, vbLf).Replace(vbCr, vbLf).Split(vbLf)
    End Function

    Private Function SortEntries(entries As List(Of TimelineEntry)) As List(Of TimelineEntry)
        Return entries.OrderBy(Function(e) e.Seconds).ToList()
    End Function
End Module
