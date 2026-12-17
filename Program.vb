Imports System.Windows.Forms

Public Module Program

    <STAThread>
    Public Function Main(args As String()) As Integer
        Dim selfTestDir As String = Nothing
        Dim demo = False
        Dim i As Integer = 0
        While i < args.Length
            Dim a = args(i).ToLowerInvariant()
            If a = "--selftest" Then
                selfTestDir = If(i + 1 < args.Length AndAlso Not args(i + 1).StartsWith("--"),
                                 args(i + 1), "selftest-output")
                i += 1
            ElseIf a = "--demo" Then
                demo = True
            End If
            i += 1
        End While

        If selfTestDir IsNot Nothing Then
            Return SelfTestRunner.Run(selfTestDir)
        End If

        Application.SetHighDpiMode(HighDpiMode.SystemAware)
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)
        AddHandler Application.ThreadException,
            Sub(sender, e) HandleCrash(e.Exception)
        AddHandler AppDomain.CurrentDomain.UnhandledException,
            Sub(sender, e) HandleCrash(TryCast(e.ExceptionObject, Exception))
        Application.Run(CreateMainForm(demo))
        Return 0
    End Function

    ' 有料版はこの関数だけ差し替えて ProMainForm を返す。
    Public Function CreateMainForm(demo As Boolean) As Form
        Return New MainForm(demo)
    End Function

    Private Sub HandleCrash(ex As Exception)
        If ex Is Nothing Then Return
        Dim logPath = Diagnostics.SaveCrashLog(ex)
        MessageBox.Show(
            $"予期しないエラーが発生しました。{vbLf}{ex.Message}{vbLf}{vbLf}" &
            $"クラッシュログ: {If(String.IsNullOrEmpty(logPath), "(保存できませんでした)", logPath)}",
            "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error)
    End Sub
End Module
