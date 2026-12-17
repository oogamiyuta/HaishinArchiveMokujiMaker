' デモ・selftest用ダミーデータ(実在の配信・人物とは無関係)。
Public Module SampleData

    Public Function SampleSrt() As String
        Return String.Join(vbCrLf, {
            "1", "00:00:02,000 --> 00:00:06,000", "みなさんこんばんは、配信を始めます", "",
            "2", "00:00:07,000 --> 00:00:12,000", "今日は新しいゲームをプレイします", "",
            "3", "00:02:30,000 --> 00:02:36,000", "さて、ゲーム画面に切り替えます", "",
            "4", "00:02:37,000 --> 00:02:42,000", "まずはチュートリアルから進めます", "",
            "5", "00:15:00,000 --> 00:15:06,000", "次にボス戦に挑戦します", "",
            "6", "00:15:07,000 --> 00:15:12,000", "回復アイテムを準備しておきます", "",
            "7", "00:32:10,000 --> 00:32:16,000", "それでは質問コーナーに入ります", "",
            "8", "00:32:17,000 --> 00:32:22,000", "コメントの質問を読んでいきます", "",
            "9", "00:45:00,000 --> 00:45:06,000", "最後にまとめと告知をします", "",
            "10", "00:45:07,000 --> 00:45:12,000", "次回配信は週末の予定です", ""})
    End Function

    Public Function SampleChatLog() As String
        Dim lines As New List(Of String)
        lines.Add("0:01 視聴者A: こんばんは")
        lines.Add("0:20 視聴者B: 始まった")
        lines.Add("1:10 視聴者A: 音声聞こえてます")
        lines.Add("5:00 視聴者C: いい感じ")
        ' 10:00付近にコメント集中(盛り上がり)
        For i As Integer = 0 To 19
            lines.Add($"10:{i:00} 視聴者{i Mod 5}: すごい! www")
        Next
        lines.Add("20:00 視聴者B: 落ち着いてきた")
        ' 30:00付近にも集中
        For i As Integer = 0 To 15
            lines.Add($"30:{i:00} 視聴者{i Mod 4}: 草 888")
        Next
        lines.Add("40:00 視聴者A: おつかれさま")
        Return String.Join(vbCrLf, lines)
    End Function

    Public Function SampleEntries() As List(Of TimelineEntry)
        Return Parsers.ParseAuto("sample.srt", SampleSrt())
    End Function
End Module
