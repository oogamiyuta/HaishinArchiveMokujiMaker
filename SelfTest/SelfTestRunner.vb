Imports System.IO
Imports System.Text

' 自動検証(selftest)。ダミーSRT/チャットログのみを使い、実ファイルには触れない。
' 結果は selftest-report.txt に書き、全合格で終了コード0。

Public Module SelfTestRunner
    Private _lines As List(Of String)
    Private _passed As Integer
    Private _failed As Integer

    Private Sub Check(name As String, condition As Boolean, detail As String)
        If condition Then
            _passed += 1
            _lines.Add($"PASS {name}")
        Else
            _failed += 1
            _lines.Add($"FAIL {name}: {detail}")
        End If
    End Sub

    Public Function Run(outputDir As String) As Integer
        _lines = New List(Of String)
        _passed = 0
        _failed = 0
        Try
            RunChecks(outputDir)
        Catch ex As Exception
            _failed += 1
            _lines.Add("FAIL 例外: " & ex.ToString())
        End Try
        _lines.Add($"RESULT {_passed}/{_passed + _failed} passed")
        Directory.CreateDirectory(outputDir)
        File.WriteAllLines(Path.Combine(outputDir, "selftest-report.txt"),
                           _lines, New UTF8Encoding(False))
        Return If(_failed = 0, 0, 1)
    End Function

    Private Sub RunChecks(outputDir As String)
        Directory.CreateDirectory(outputDir)
        ' 1. SRT読み込み
        Dim srt = Parsers.ParseAuto("sample.srt", SampleData.SampleSrt())
        Check("SRT読み込み件数", srt.Count = 10, $"count={srt.Count}")
        Check("SRT先頭時刻と本文", srt(0).Seconds = 2 AndAlso srt(0).Text.Contains("こんばんは"),
              $"{srt(0).Seconds} {srt(0).Text}")
        Check("SRTは文字起こし判定", srt(0).Kind = SourceKind.Transcript, srt(0).Kind.ToString())

        ' 2. VTT読み込み
        Dim vttText = String.Join(vbLf, {
            "WEBVTT", "",
            "00:00:01.000 --> 00:00:04.000", "配信を始めます", "",
            "00:05:00.000 --> 00:05:04.000", "さて本編です", ""})
        Dim vtt = Parsers.ParseAuto("sample.vtt", vttText)
        Check("VTT読み込み", vtt.Count = 2 AndAlso vtt(1).Seconds = 300,
              $"count={vtt.Count}")

        ' 3. 時刻付きテキスト文字起こし
        Dim txt = Parsers.ParseAuto("memo.txt",
            "[0:05] 開始します" & vbLf & "12:34 本編に入ります")
        Check("テキスト文字起こし読み込み",
              txt.Count = 2 AndAlso txt(1).Seconds = 754 AndAlso txt(0).Kind = SourceKind.Transcript,
              $"count={txt.Count}")

        ' 4. チャットログ読み込み(名前と本文の分離)
        Dim chat = Parsers.ParseAuto("chat.txt", SampleData.SampleChatLog())
        Check("チャット判定", chat.Count > 30 AndAlso chat(0).Kind = SourceKind.Chat,
              $"count={chat.Count} kind={chat(0).Kind}")
        Check("チャット名前分離", chat(0).Speaker = "視聴者A" AndAlso chat(0).Text = "こんばんは",
              $"{chat(0).Speaker} / {chat(0).Text}")

        ' 5. 文字起こし候補抽出(0:00開始・話題転換)
        Dim cands = CandidateExtractor.Extract(srt, New ExtractOptions())
        Check("候補の先頭は0:00", cands.Count >= 3 AndAlso cands(0).Seconds = 0,
              $"count={cands.Count} first={If(cands.Count > 0, cands(0).Seconds, -1)}")
        Check("話題転換候補を含む",
              cands.Any(Function(c) Math.Abs(c.Seconds - 900) < 5),
              String.Join(", ", cands.Select(Function(c) c.Seconds.ToString())))
        Check("候補理由が付く", cands.Skip(1).All(Function(c) c.Reason <> ""),
              String.Join(" / ", cands.Select(Function(c) c.Reason)))

        ' 6. チャット盛り上がり抽出
        Dim chatCands = CandidateExtractor.Extract(chat, New ExtractOptions())
        Check("チャット盛り上がり候補",
              chatCands.Any(Function(c) Math.Abs(c.Seconds - 600) <= 30),
              String.Join(", ", chatCands.Select(Function(c) c.Seconds.ToString())))

        ' 7. チャプター文生成
        Dim chapterText = ChapterFormatter.BuildChapterText(cands)
        Check("チャプター文は0:00開始", chapterText.StartsWith("0:00 "), chapterText)
        Check("時刻表記", TimeUtil.FormatTimestamp(3723) = "1:02:03" AndAlso
              TimeUtil.FormatTimestamp(754) = "12:34" AndAlso
              TimeUtil.FormatTimestamp(0) = "0:00", TimeUtil.FormatTimestamp(3723))

        ' 8. 形式検証: 正常系は警告なし
        Dim okList As New List(Of ChapterCandidate) From {
            New ChapterCandidate With {.Seconds = 0, .Title = "開始"},
            New ChapterCandidate With {.Seconds = 600, .Title = "本編"},
            New ChapterCandidate With {.Seconds = 1800, .Title = "まとめ"}}
        Check("形式検証OK", ChapterFormatter.Validate(okList).Count = 0,
              String.Join(" / ", ChapterFormatter.Validate(okList)))

        ' 9. 形式検証: 0:00でない / 3件未満 / 10秒未満間隔 / 空見出し
        Dim badList As New List(Of ChapterCandidate) From {
            New ChapterCandidate With {.Seconds = 30, .Title = "開始"},
            New ChapterCandidate With {.Seconds = 35, .Title = ""}}
        Dim badWarnings = ChapterFormatter.Validate(badList)
        Check("0:00開始でない警告", badWarnings.Any(Function(w) w.Contains("0:00")),
              String.Join(" / ", badWarnings))
        Check("3件未満警告", badWarnings.Any(Function(w) w.Contains("3件以上")),
              String.Join(" / ", badWarnings))
        Check("10秒未満間隔警告", badWarnings.Any(Function(w) w.Contains("10秒未満")),
              String.Join(" / ", badWarnings))
        Check("空見出し警告", badWarnings.Any(Function(w) w.Contains("見出しが空")),
              String.Join(" / ", badWarnings))

        ' 10. 時刻パース
        Dim sec As Double
        Check("時刻パース", TimeUtil.TryParseTimestamp("1:02:03", sec) AndAlso sec = 3723 AndAlso
              Not TimeUtil.TryParseTimestamp("abc", sec), sec.ToString())

        ' 11. 近すぎる候補の間引き
        Dim closeList As New List(Of ChapterCandidate) From {
            New ChapterCandidate With {.Seconds = 0, .Title = "開始", .Score = 100},
            New ChapterCandidate With {.Seconds = 610, .Title = "A", .Score = 50},
            New ChapterCandidate With {.Seconds = 620, .Title = "B", .Score = 40},
            New ChapterCandidate With {.Seconds = 1800, .Title = "C", .Score = 30}}
        Dim thinned = CandidateExtractor.ThinOut(closeList, New ExtractOptions())
        Check("近接候補の間引き", thinned.Count = 3 AndAlso
              thinned.Any(Function(c) c.Title = "A") AndAlso
              Not thinned.Any(Function(c) c.Title = "B"),
              String.Join(", ", thinned.Select(Function(c) c.Title)))

        ' 12. 無料版ゲート
        Check("無料版ゲート", Not EditionGate.IsPro AndAlso
              Not EditionGate.CanMultiSource AndAlso Not EditionGate.CanFileExport,
              EditionGate.DisplayName)

        ' サンプル出力を残す(目視確認用、ダミーのみ)
        File.WriteAllText(Path.Combine(outputDir, "sample-chapters.txt"),
                          chapterText, New UTF8Encoding(False))
    End Sub
End Module
