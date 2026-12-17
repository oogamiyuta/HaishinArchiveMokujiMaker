Imports System.IO
Imports System.Text
Imports System.Windows.Forms

' 配信アーカイブ目次メーカー メイン画面(無料版)。
' 有料版(ProMainForm)はこの画面を継承し、複数ソース統合・スコア調整・
' プリセット・ファイル出力・プロジェクト保存の操作を追加する。
Public Class MainForm
    Inherits Form

    Protected ReadOnly Entries As New List(Of TimelineEntry)
    Protected ReadOnly Candidates As New List(Of ChapterCandidate)
    Protected ReadOnly Options As New ExtractOptions()
    Protected SourceName As String = ""

    Protected WithEvents Grid As New DataGridView()
    Private ReadOnly _status As New Label()
    Private ReadOnly _chapterBox As New TextBox()
    Private ReadOnly _warningBox As New TextBox()
    Private ReadOnly _topPanel As New FlowLayoutPanel()
    Private _refreshing As Boolean = False

    Public Sub New(demo As Boolean)
        Text = $"配信アーカイブ目次メーカー({EditionGate.DisplayName})"
        Width = 1080
        Height = 720
        MinimumSize = New Drawing.Size(860, 560)
        StartPosition = FormStartPosition.CenterScreen
        Font = New Drawing.Font("Yu Gothic UI", 10.0F)

        _topPanel.Dock = DockStyle.Top
        _topPanel.AutoSize = True
        _topPanel.WrapContents = True
        _topPanel.Padding = New Padding(8, 8, 8, 4)

        AddButton("ファイルを開く(文字起こし/チャット)", AddressOf OnOpenFile)
        AddButton("候補を抽出", AddressOf OnExtract)
        AddButton("行を追加", AddressOf OnAddRow)
        AddButton("選択行を削除", AddressOf OnDeleteRow)
        AddButton("チャプター文をコピー", AddressOf OnCopyChapter)
        AddExtraControls(_topPanel)

        _status.Dock = DockStyle.Top
        _status.AutoSize = True
        _status.Padding = New Padding(10, 2, 10, 6)
        _status.Text = "SRT / VTT / 時刻付きテキスト(文字起こし・チャットログ)を開いてください。候補は目安です。見出しと時刻は表で直接編集できます。"

        SetupGrid()

        Dim bottom As New SplitContainer With {
            .Dock = DockStyle.Bottom, .Height = 170,
            .Orientation = Orientation.Vertical}
        _chapterBox.Multiline = True
        _chapterBox.ReadOnly = True
        _chapterBox.ScrollBars = ScrollBars.Vertical
        _chapterBox.Dock = DockStyle.Fill
        _chapterBox.Font = New Drawing.Font("Consolas", 10.0F)
        _warningBox.Multiline = True
        _warningBox.ReadOnly = True
        _warningBox.ScrollBars = ScrollBars.Vertical
        _warningBox.Dock = DockStyle.Fill
        _warningBox.ForeColor = Drawing.Color.DarkRed
        bottom.Panel1.Controls.Add(WrapWithCaption("チャプター文プレビュー(概要欄へ貼り付け)", _chapterBox))
        bottom.Panel2.Controls.Add(WrapWithCaption("形式チェック(0:00開始 / 3件以上 / 10秒以上間隔)", _warningBox))

        Controls.Add(Grid)
        Controls.Add(bottom)
        Controls.Add(_status)
        Controls.Add(_topPanel)

        If demo Then LoadDemo()
        RefreshAll()
    End Sub

    ' 有料版が追加操作を載せる場所。無料版は案内のみ。
    Protected Overridable Sub AddExtraControls(panel As FlowLayoutPanel)
        Dim note As New Label With {
            .Text = "有料版: 複数ソース統合 / スコア調整 / 定型見出しプリセット / ファイル出力 / プロジェクト保存",
            .AutoSize = True, .Padding = New Padding(8, 8, 0, 0),
            .ForeColor = Drawing.Color.DimGray}
        panel.Controls.Add(note)
    End Sub

    ' 有料版は複数ソース統合・重み付き抽出へ差し替える。
    Protected Overridable Function ExtractCandidates() As List(Of ChapterCandidate)
        Return CandidateExtractor.Extract(Entries, Options)
    End Function

    Protected Function AddButton(text As String, handler As EventHandler) As Button
        Dim btn As New Button With {.Text = text, .AutoSize = True,
                                    .Padding = New Padding(8, 4, 8, 4),
                                    .Margin = New Padding(0, 0, 8, 6)}
        AddHandler btn.Click, handler
        _topPanel.Controls.Add(btn)
        Return btn
    End Function

    Private Function WrapWithCaption(caption As String, inner As Control) As Panel
        Dim panel As New Panel With {.Dock = DockStyle.Fill}
        Dim label As New Label With {.Text = caption, .Dock = DockStyle.Top,
                                     .AutoSize = True, .Padding = New Padding(6, 4, 6, 2)}
        panel.Controls.Add(inner)
        panel.Controls.Add(label)
        Return panel
    End Function

    Private Sub SetupGrid()
        Grid.Dock = DockStyle.Fill
        Grid.AllowUserToAddRows = False
        Grid.AllowUserToDeleteRows = False
        Grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        Grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        Grid.RowHeadersVisible = False
        Dim colSel As New DataGridViewCheckBoxColumn With {
            .Name = "Selected", .HeaderText = "採用", .FillWeight = 8}
        Dim colTime As New DataGridViewTextBoxColumn With {
            .Name = "Time", .HeaderText = "時刻(編集可)", .FillWeight = 14}
        Dim colTitle As New DataGridViewTextBoxColumn With {
            .Name = "Title", .HeaderText = "見出し(編集可)", .FillWeight = 38}
        Dim colScore As New DataGridViewTextBoxColumn With {
            .Name = "Score", .HeaderText = "スコア", .FillWeight = 10, .ReadOnly = True}
        Dim colReason As New DataGridViewTextBoxColumn With {
            .Name = "Reason", .HeaderText = "候補の理由(目安)", .FillWeight = 30, .ReadOnly = True}
        Grid.Columns.AddRange(colSel, colTime, colTitle, colScore, colReason)
    End Sub

    Protected Sub LoadDemo()
        Entries.Clear()
        Entries.AddRange(SampleData.SampleEntries())
        SourceName = "サンプル文字起こし(ダミー)"
        Candidates.Clear()
        Candidates.AddRange(ExtractCandidates())
        _status.Text = $"{SourceName} を読み込みました({Entries.Count}行)。候補{ Candidates.Count}件を抽出しました。"
    End Sub

    Protected Sub LoadSourceFile(path As String, target As List(Of TimelineEntry))
        Dim content = File.ReadAllText(path, Encoding.UTF8)
        Dim parsed = Parsers.ParseAuto(path, content)
        If parsed.Count = 0 Then
            Throw New InvalidOperationException(
                "時刻付きの行を読み取れませんでした。SRT / VTT / 「1:23 発言」形式のテキストか確認してください。")
        End If
        target.Clear()
        target.AddRange(parsed)
    End Sub

    Private Sub OnOpenFile(sender As Object, e As EventArgs)
        Using dlg As New OpenFileDialog()
            dlg.Title = "文字起こし / チャットログを開く"
            dlg.Filter = "対応ファイル(*.srt;*.vtt;*.txt;*.log)|*.srt;*.vtt;*.txt;*.log|すべてのファイル(*.*)|*.*"
            If dlg.ShowDialog() <> DialogResult.OK Then Return
            Try
                LoadSourceFile(dlg.FileName, Entries)
                SourceName = IO.Path.GetFileName(dlg.FileName)
                Candidates.Clear()
                Candidates.AddRange(ExtractCandidates())
                Dim kindText = If(Entries(0).Kind = SourceKind.Chat, "チャットログ", "文字起こし")
                _status.Text = $"{SourceName}({kindText}、{Entries.Count}行)を読み込み、候補{Candidates.Count}件を抽出しました。見出しを確認して編集してください。"
                RefreshAll()
            Catch ex As Exception
                MessageBox.Show(ex.Message, "読み込みエラー", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            End Try
        End Using
    End Sub

    Private Sub OnExtract(sender As Object, e As EventArgs)
        If Entries.Count = 0 Then
            MessageBox.Show("先にファイルを開いてください。", "候補抽出",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Candidates.Clear()
        Candidates.AddRange(ExtractCandidates())
        _status.Text = $"候補{Candidates.Count}件を抽出しました(目安です。採用・見出し・時刻を編集してください)。"
        RefreshAll()
    End Sub

    Private Sub OnAddRow(sender As Object, e As EventArgs)
        Dim lastSec = If(Candidates.Count > 0, Candidates.Max(Function(c) c.Seconds) + 60, 0)
        Candidates.Add(New ChapterCandidate With {
            .Seconds = lastSec, .Title = "新しいチャプター",
            .Score = 0, .Reason = "手動追加", .Selected = True})
        RefreshAll()
    End Sub

    Private Sub OnDeleteRow(sender As Object, e As EventArgs)
        If Grid.CurrentRow Is Nothing Then Return
        Dim idx = Grid.CurrentRow.Index
        If idx >= 0 AndAlso idx < Candidates.Count Then
            Candidates.RemoveAt(idx)
            RefreshAll()
        End If
    End Sub

    Private Sub OnCopyChapter(sender As Object, e As EventArgs)
        Dim text = ChapterFormatter.BuildChapterText(Candidates)
        If text = "" Then
            MessageBox.Show("採用中のチャプターがありません。", "コピー",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Clipboard.SetText(text)
        Dim warnings = ChapterFormatter.Validate(Candidates)
        _status.Text = If(warnings.Count = 0,
            "チャプター文をコピーしました。YouTubeの概要欄へ貼り付けてください。",
            $"チャプター文をコピーしましたが、形式チェックの警告が{warnings.Count}件あります。右下を確認してください。")
    End Sub

    Private Sub Grid_CellEndEdit(sender As Object, e As DataGridViewCellEventArgs) Handles Grid.CellEndEdit
        If _refreshing OrElse e.RowIndex < 0 OrElse e.RowIndex >= Candidates.Count Then Return
        Dim cand = Candidates(e.RowIndex)
        Dim cell = Grid.Rows(e.RowIndex).Cells(e.ColumnIndex)
        Select Case Grid.Columns(e.ColumnIndex).Name
            Case "Time"
                Dim sec As Double
                If TimeUtil.TryParseTimestamp(CStr(cell.Value), sec) Then
                    cand.Seconds = Math.Floor(sec)
                Else
                    MessageBox.Show("時刻は 0:00 / 12:34 / 1:02:03 の形式で入力してください。",
                                    "時刻入力", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                End If
            Case "Title"
                cand.Title = CStr(cell.Value)
            Case "Selected"
                cand.Selected = CBool(cell.Value)
        End Select
        RefreshAll()
    End Sub

    Private Sub Grid_CurrentCellDirtyStateChanged(sender As Object, e As EventArgs) _
        Handles Grid.CurrentCellDirtyStateChanged
        If Grid.IsCurrentCellDirty AndAlso TypeOf Grid.CurrentCell Is DataGridViewCheckBoxCell Then
            Grid.CommitEdit(DataGridViewDataErrorContexts.Commit)
        End If
    End Sub

    Protected Sub RefreshAll()
        _refreshing = True
        Try
            Dim ordered = Candidates.OrderBy(Function(c) c.Seconds).ToList()
            Candidates.Clear()
            Candidates.AddRange(ordered)
            Grid.Rows.Clear()
            For Each c In Candidates
                Grid.Rows.Add(c.Selected, TimeUtil.FormatTimestamp(c.Seconds),
                              c.Title, c.Score.ToString("0.0"), c.Reason)
            Next
            _chapterBox.Text = ChapterFormatter.BuildChapterText(Candidates)
            Dim warnings = ChapterFormatter.Validate(Candidates)
            _warningBox.Text = If(warnings.Count = 0,
                "形式OKです(0:00開始 / 3件以上 / 10秒以上間隔)。",
                String.Join(vbCrLf, warnings.Select(Function(w) "・" & w)))
            _warningBox.ForeColor = If(warnings.Count = 0,
                Drawing.Color.DarkGreen, Drawing.Color.DarkRed)
        Finally
            _refreshing = False
        End Try
    End Sub

    Protected Sub SetStatus(text As String)
        _status.Text = text
    End Sub
End Class
