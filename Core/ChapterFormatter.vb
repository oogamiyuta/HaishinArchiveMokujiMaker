' YouTubeチャプター文の生成と形式検証。
' YouTubeの要件(概要欄チャプター): 最初のタイムスタンプが0:00、
' チャプターが3件以上、各チャプターが10秒以上、時刻順であること。
Public Module ChapterFormatter

    Public Function SelectedSorted(candidates As List(Of ChapterCandidate)) As List(Of ChapterCandidate)
        If candidates Is Nothing Then Return New List(Of ChapterCandidate)
        Return candidates.Where(Function(c) c.Selected).
                          OrderBy(Function(c) c.Seconds).ToList()
    End Function

    Public Function BuildChapterText(candidates As List(Of ChapterCandidate)) As String
        Dim lines = SelectedSorted(candidates).
            Select(Function(c) $"{TimeUtil.FormatTimestamp(c.Seconds)} {c.Title.Trim()}")
        Return String.Join(vbCrLf, lines)
    End Function

    ' 問題点の一覧を返す。空なら形式OK
    Public Function Validate(candidates As List(Of ChapterCandidate)) As List(Of String)
        Dim warnings As New List(Of String)
        Dim selected = SelectedSorted(candidates)

        If selected.Count = 0 Then
            warnings.Add("採用中のチャプターがありません。候補を抽出して採用にチェックしてください。")
            Return warnings
        End If
        If selected(0).Seconds <> 0 Then
            warnings.Add($"最初のチャプターは0:00から始める必要があります(現在 {TimeUtil.FormatTimestamp(selected(0).Seconds)})。")
        End If
        If selected.Count < 3 Then
            warnings.Add($"チャプターは3件以上必要です(現在{selected.Count}件)。")
        End If
        For i As Integer = 0 To selected.Count - 1
            Dim c = selected(i)
            If String.IsNullOrWhiteSpace(c.Title) Then
                warnings.Add($"{TimeUtil.FormatTimestamp(c.Seconds)} の見出しが空です。")
            End If
            If c.Seconds < 0 Then
                warnings.Add($"{TimeUtil.FormatTimestamp(c.Seconds)} の時刻が不正です。")
            End If
            If i > 0 Then
                Dim interval = c.Seconds - selected(i - 1).Seconds
                If interval < 10 Then
                    warnings.Add($"{TimeUtil.FormatTimestamp(selected(i - 1).Seconds)} と {TimeUtil.FormatTimestamp(c.Seconds)} の間隔が10秒未満です({Math.Round(interval)}秒)。各チャプターは10秒以上必要です。")
                End If
            End If
        Next
        Dim dup = selected.GroupBy(Function(c) c.Seconds).Where(Function(g) g.Count() > 1)
        For Each g In dup
            warnings.Add($"{TimeUtil.FormatTimestamp(g.Key)} に同じ時刻のチャプターが複数あります。")
        Next
        Return warnings
    End Function
End Module
