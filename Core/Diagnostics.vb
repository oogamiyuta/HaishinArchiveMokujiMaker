Imports System.IO
Imports System.Text

Public Module Diagnostics
    Public Function SaveCrashLog(ex As Exception) As String
        Try
            Dim dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "HaishinArchiveMokujiMaker", "logs")
            Directory.CreateDirectory(dir)
            Dim filePath = IO.Path.Combine(dir,
                "crash-" & DateTime.Now.ToString("yyyyMMdd-HHmmss") & ".log")
            File.WriteAllText(filePath,
                DateTime.Now.ToString("o") & vbCrLf & ex.ToString(),
                New UTF8Encoding(False))
            Return filePath
        Catch
            Return ""
        End Try
    End Function
End Module
