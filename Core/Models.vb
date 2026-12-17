' 配信アーカイブ目次メーカー 共通モデル。
' チャットログ / 文字起こし(SRT・VTT・テキスト)を時刻付き行へ変換し、
' チャプター候補(時刻+見出し+スコア+理由)を作るための型。

Public Enum SourceKind
    Transcript = 0
    Chat = 1
End Enum

Public Class TimelineEntry
    Public Property Seconds As Double
    Public Property EndSeconds As Double
    Public Property Text As String = ""
    Public Property Speaker As String = ""
    Public Property Kind As SourceKind = SourceKind.Transcript
End Class

Public Class ChapterCandidate
    Public Property Seconds As Double
    Public Property Title As String = ""
    Public Property Score As Double
    Public Property Reason As String = ""
    Public Property Selected As Boolean = True

    Public Function Clone() As ChapterCandidate
        Return New ChapterCandidate With {
            .Seconds = Seconds, .Title = Title, .Score = Score,
            .Reason = Reason, .Selected = Selected}
    End Function
End Class

Public Class ExtractOptions
    ' 話題転換とみなす無音・間隔(秒)
    Public Property GapThresholdSeconds As Double = 8.0
    ' 候補同士の最小間隔(秒)。近すぎる候補はスコアの高い方へ寄せる
    Public Property MinIntervalSeconds As Double = 60.0
    ' 候補の最大件数(0:00開始を含む)
    Public Property MaxCandidates As Integer = 30
    ' スコア重み(有料版で調整可能。無料版は既定値)
    Public Property GapWeight As Double = 1.0
    Public Property KeywordWeight As Double = 1.0
    Public Property ChatSpikeWeight As Double = 1.0
End Class

Public Module TimeUtil
    ' 秒 -> YouTubeチャプター表記(0:00 / 12:34 / 1:02:03)
    Public Function FormatTimestamp(totalSeconds As Double) As String
        Dim s = Math.Max(0, CInt(Math.Floor(totalSeconds)))
        Dim h = s \ 3600
        Dim m = (s Mod 3600) \ 60
        Dim sec = s Mod 60
        If h > 0 Then
            Return $"{h}:{m:00}:{sec:00}"
        End If
        Return $"{m}:{sec:00}"
    End Function

    ' "1:02:03" / "12:34" / "90" / "1:02:03,500" を秒へ。失敗時 False
    Public Function TryParseTimestamp(text As String, ByRef seconds As Double) As Boolean
        seconds = 0
        If String.IsNullOrWhiteSpace(text) Then Return False
        Dim t = text.Trim().Trim("["c, "]"c, "("c, ")"c)
        t = t.Replace(","c, "."c)
        Dim parts = t.Split(":"c)
        Try
            If parts.Length = 1 Then
                seconds = Double.Parse(parts(0), Globalization.CultureInfo.InvariantCulture)
            ElseIf parts.Length = 2 Then
                seconds = Double.Parse(parts(0), Globalization.CultureInfo.InvariantCulture) * 60 +
                          Double.Parse(parts(1), Globalization.CultureInfo.InvariantCulture)
            ElseIf parts.Length = 3 Then
                seconds = Double.Parse(parts(0), Globalization.CultureInfo.InvariantCulture) * 3600 +
                          Double.Parse(parts(1), Globalization.CultureInfo.InvariantCulture) * 60 +
                          Double.Parse(parts(2), Globalization.CultureInfo.InvariantCulture)
            Else
                Return False
            End If
        Catch
            Return False
        End Try
        Return seconds >= 0
    End Function
End Module
