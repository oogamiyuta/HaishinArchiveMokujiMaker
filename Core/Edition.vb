' 無料版/有料版の出し分け(無料版ビルド)。
' 無料版: 文字起こし/チャットログ読み込み(1ソース)+候補抽出+手動編集+チャプター文コピー。
' 有料版(BOOTHで販売): 複数ソース統合、候補スコア調整、定型見出しプリセット、
' ファイル出力(チャプター文/CSV)、プロジェクト保存。
' 有料版の実装はこのリポジトリには含まれず、無料版では案内表示のみ行う。
' 版はビルドで固定され、実行時の切替はない。

Public Enum Edition
    Free = 0
    Pro = 1
End Enum

Public Module EditionGate
    Public ReadOnly Property Current As Edition
        Get
            Return Edition.Free
        End Get
    End Property

    Public ReadOnly Property IsPro As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property DisplayName As String
        Get
            Return "無料版"
        End Get
    End Property

    Public ReadOnly Property CanMultiSource As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanScoreAdjust As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanPresets As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanFileExport As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanProjectSave As Boolean
        Get
            Return False
        End Get
    End Property
End Module
