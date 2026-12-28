Imports System.IO
Imports System.Media
Imports System.Text.RegularExpressions
Imports Newtonsoft.Json.Linq

Namespace checkForUpdates
    Module checkForUpdatesModule
        ' Change these variables whenever you import this module into a program's code to handle software updates.
        Public Const strMessageBoxTitleText As String = "Hasher"
        Public Const strProgramName As String = "Hasher"
        Public Const strGitHubRepoName As String = "Hasher"
        Public Const strTomsUpdaterGitHubRepoName As String = "TomsUpdater"
        Public Const programCode As String = "hasher"
        ' Change these variables whenever you import this module into a program's code to handle software updates.

        Public ReadOnly versionInfo As New Version(Application.ProductVersion)
        Public ReadOnly strDisplayVersionString As String = $"{versionInfo.Major}.{versionInfo.Minor} Build {versionInfo.Build}"

        Sub New()
            If File.Exists("tom") Then strDisplayVersionString &= $" (Update {versionInfo.Revision})"
        End Sub
    End Module

    Class CheckForUpdatesClass
        Public windowObject As Form1

        Public Sub New(inputWindowObject As Form1)
            windowObject = inputWindowObject
        End Sub

        Public Shared Function GetLatestVersionFromTagOnGitHub(repo As String, boolStripV As Boolean) As String
            Dim HttpHelper As HttpHelper = CreateNewHTTPHelperObject()
            Dim strJSONData As String = Nothing

            If HttpHelper.GetWebData($"https://api.github.com/repos/trparky/{repo}/releases/latest", strJSONData, False) Then
                Dim release As JObject = JObject.Parse(strJSONData)
                Dim latestTag As String = release.Value(Of String)("tag_name")

                If String.IsNullOrWhiteSpace(latestTag) Then Return Nothing

                If boolStripV Then latestTag = latestTag.TrimStart("v"c)

                Return latestTag
            Else
                Dim headers As Net.WebHeaderCollection = HttpHelper.GetHTTPResponseHeaders()

                If headers?("X-RateLimit-Remaining")?.Trim() = "0" Then
                    Dim longUnixTime As Long

                    If Long.TryParse(headers?("X-RateLimit-Reset"), longUnixTime) AndAlso longUnixTime >= 0 AndAlso longUnixTime <= 253402300799L Then
                        Dim resetTime As DateTimeOffset = DateTimeOffset.FromUnixTimeSeconds(longUnixTime)
                        Dim timeUntilReset As TimeSpan = resetTime - DateTimeOffset.UtcNow

                        If timeUntilReset < TimeSpan.Zero Then
                            timeUntilReset = TimeSpan.Zero
                        End If

                        MsgBox($"GitHub API rate limit reached. Please wait {Math.Floor(timeUntilReset.TotalMinutes)} minutes and {timeUntilReset.Seconds} seconds before trying again.", MsgBoxStyle.Critical, strMessageBoxTitleText)
                    Else
                        MsgBox("GitHub API rate limit reached. Please try again later.", MsgBoxStyle.Critical, strMessageBoxTitleText)
                    End If
                Else
                    MsgBox("Failed to retrieve the latest version information from GitHub. Please try again later.", MsgBoxStyle.Critical, strMessageBoxTitleText)
                End If

                Return Nothing
            End If
        End Function

        Private Shared Function CanWriteToFolder(folderPath As String) As Boolean
            ' We make sure we get valid folder path by taking off the leading slash.
            If folderPath.EndsWith("\"c) Then folderPath = folderPath.Substring(0, folderPath.Length - 1)
            If String.IsNullOrEmpty(folderPath) OrElse Not Directory.Exists(folderPath) Then Return False

            Try
                File.Create(Path.Combine(folderPath, Guid.NewGuid().ToString() & ".tmp"), 1, FileOptions.DeleteOnClose).Close()
                Return True
            Catch ex As Exception
                Return False
            End Try
        End Function

        Public Shared Function CreateNewHTTPHelperObject() As HttpHelper
            Dim httpHelper As New HttpHelper With {
                .SetUserAgent = CreateHTTPUserAgentHeaderString(),
                .UseHTTPCompression = True,
                .SetProxyMode = True
            }
            httpHelper.AddHTTPHeader("PROGRAM_NAME", strProgramName)
            httpHelper.AddHTTPHeader("PROGRAM_VERSION", strDisplayVersionString)
            httpHelper.AddHTTPHeader("OPERATING_SYSTEM", GetFullOSVersionString())

            Return httpHelper
        End Function

        Private Shared Function SHA256ChecksumStream(ByRef stream As Stream) As String
            Using SHA256Engine As Security.Cryptography.SHA256 = Security.Cryptography.SHA256.Create()
                Return Convert.ToHexStringLower(SHA256Engine.ComputeHash(stream))
            End Using
        End Function

        Private Function VerifyChecksum(urlOfChecksumFile As String, ByRef memStream As MemoryStream, ByRef httpHelper As HttpHelper, boolGiveUserAnErrorMessage As Boolean) As Boolean
            Dim checksumFromWeb As String = Nothing
            memStream.Position = 0

            Try
                If httpHelper.GetWebData(urlOfChecksumFile, checksumFromWeb) Then
                    Dim regexObject As New Regex("([a-zA-Z0-9]{64})")

                    ' Checks to see if we have a valid SHA256 file.
                    If regexObject.IsMatch(checksumFromWeb) Then
                        ' Now that we have a valid SHA256 file we need to parse out what we want.
                        checksumFromWeb = regexObject.Match(checksumFromWeb).Groups(1).Value.Trim()

                        ' Now we do the actual checksum verification by passing the name of the file to the SHA256() function
                        ' which calculates the checksum of the file on disk. We then compare it to the checksum from the web.
                        If SHA256ChecksumStream(memStream).Equals(checksumFromWeb, StringComparison.OrdinalIgnoreCase) Then
                            Return True ' OK, things are good; the file passed checksum verification so we return True.
                        Else
                            ' The checksums don't match. Oops.
                            If boolGiveUserAnErrorMessage Then
                                windowObject.Invoke(Sub() MsgBox("There was an error in the download, checksums don't match. Update process aborted.", MsgBoxStyle.Critical, strMessageBoxTitleText))
                            End If

                            Return False
                        End If
                    Else
                        If boolGiveUserAnErrorMessage Then
                            windowObject.Invoke(Sub() MsgBox("Invalid SHA2 file detected. Update process aborted.", MsgBoxStyle.Critical, strMessageBoxTitleText))
                        End If

                        Return False
                    End If
                Else
                    If boolGiveUserAnErrorMessage Then
                        windowObject.Invoke(Sub() MsgBox("There was an error downloading the checksum verification file. Update process aborted.", MsgBoxStyle.Critical, strMessageBoxTitleText))
                    End If

                    Return False
                End If
            Catch ex As Exception
                If boolGiveUserAnErrorMessage Then
                    windowObject.Invoke(Sub() MsgBox("There was an error downloading the checksum verification file. Update process aborted.", MsgBoxStyle.Critical, strMessageBoxTitleText))
                End If

                Return False
            End Try
        End Function

        Private Sub DownloadAndPerformUpdate()
            Try
                Dim httpHelper As HttpHelper = CreateNewHTTPHelperObject()
                Dim strUpdaterURL As String = $"https://github.com/trparky/{strTomsUpdaterGitHubRepoName}/releases/latest/download/updater.exe"
                Dim updaterSHA256URL As String = $"{strUpdaterURL}.sha2"

                Using memoryStream As New MemoryStream()
                    If Not httpHelper.DownloadFile(strUpdaterURL, memoryStream, False) Then
                        windowObject.Invoke(Sub() MsgBox("There was an error while downloading required files.", MsgBoxStyle.Critical, strMessageBoxTitleText))
                        Exit Sub
                    End If

                    If Not VerifyChecksum(updaterSHA256URL, memoryStream, httpHelper, True) Then
                        windowObject.Invoke(Sub() MsgBox("There was an error while downloading required files.", MsgBoxStyle.Critical, strMessageBoxTitleText))
                        Exit Sub
                    End If

                    memoryStream.Position = 0

                    Using fileStream As New FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "updater.exe"), FileMode.OpenOrCreate)
                        memoryStream.CopyTo(fileStream)
                    End Using
                End Using

                SaveApplicationSettingsToFile(strPathToConfigBackupFile)

                Dim startInfo As New ProcessStartInfo With {
                    .FileName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "updater.exe"),
                    .Arguments = $"--programcode={programCode}"
                }
                If Not CanWriteToFolder(AppDomain.CurrentDomain.BaseDirectory) Then startInfo.Verb = "runas"
                Process.Start(startInfo)

                Process.GetCurrentProcess.Kill()
            Catch ex As Exception
                Dim strCrashFile As String = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Free SysLog Crash Details.log")
                If File.Exists(strCrashFile) Then File.Delete(strCrashFile)
                File.WriteAllText(strCrashFile, $"{ex.Message} -- {ex.StackTrace}")

                MsgBox($"An error occurred while attempting to update the program. Crash data has been written to a file named ""Hasher Crash Details.log"".{vbCrLf}{vbCrLf}Windows Explorer will open to the file location.", MsgBoxStyle.Critical, strMessageBoxTitleText)

                SelectFileInWindowsExplorer(strCrashFile)
            End Try
        End Sub

        ''' <summary>Creates a User Agent String for this program to be used in HTTP requests.</summary>
        ''' <returns>String type.</returns>
        Private Shared Function CreateHTTPUserAgentHeaderString() As String
            Dim versionInfo As String() = Application.ProductVersion.Split(".")
            Dim versionString As String = $"{versionInfo(0)}.{versionInfo(1)} Build {versionInfo(2)}"
            Return $"{strProgramName} version {versionString} on {GetFullOSVersionString()}"
        End Function

        Private Shared Function GetFullOSVersionString() As String
            Try
                Dim osVersion As Version = Environment.OSVersion.Version
                Dim intOSMajorVersion As Integer = osVersion.Major
                Dim intOSMinorVersion As Integer = osVersion.Minor
                Dim strDotNetVersion As String = $"{Environment.Version.Major}.{Environment.Version.Minor}"
                Dim strOSName As String

                If intOSMajorVersion = 6 And intOSMinorVersion = 1 Then
                    strOSName = "Windows 7"
                ElseIf intOSMajorVersion = 6 And intOSMinorVersion = 2 Then
                    strOSName = "Windows 8"
                ElseIf intOSMajorVersion = 6 And intOSMinorVersion = 3 Then
                    strOSName = "Windows 8.1"
				ElseIf intOSMajorVersion = 10 Then
                    strOSName = $"Windows {If(osVersion.Build >= 22000, "11", "10")}"
                Else
                    strOSName = $"Windows NT {intOSMajorVersion}.{intOSMinorVersion}"
                End If

                Return $"{strOSName} {If(Environment.Is64BitOperatingSystem, "64", "32")}-bit (Microsoft .NET {strDotNetVersion})"
            Catch ex As Exception
                Try
                    Return $"Unknown Windows Operating System ({Environment.OSVersion.VersionString})"
                Catch ex2 As Exception
                    Return "Unknown Windows Operating System"
                End Try
            End Try
        End Function

        Private Function BackgroundThreadMessageBox(strMsgBoxPrompt As String, strMsgBoxTitle As String) As MsgBoxResult
            If windowObject.InvokeRequired Then
                Return windowObject.Invoke(New Func(Of MsgBoxResult)(Function() MsgBox(strMsgBoxPrompt, MsgBoxStyle.Question + MsgBoxStyle.YesNo, strMsgBoxTitle)))
            Else
                Return MsgBox(strMsgBoxPrompt, MsgBoxStyle.Question + MsgBoxStyle.YesNo, strMsgBoxTitle)
            End If
        End Function

        Private Shared Function CanWePing(hostName As String, Optional timeoutMilliseconds As Integer = 3000) As Boolean
            If String.IsNullOrWhiteSpace(hostName) Then
                Throw New ArgumentException("A hostname or IP address is required.", NameOf(hostName))
            End If

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(timeoutMilliseconds)

            Using ping As New Net.NetworkInformation.Ping()
                Return ping.Send(hostName, timeoutMilliseconds).Status = System.Net.NetworkInformation.IPStatus.Success
            End Using
        End Function

        Public Sub CheckForUpdates(Optional boolShowMessageBox As Boolean = True)
            windowObject.Invoke(Sub()
                                    windowObject.btnCheckForUpdates.Enabled = False
                                End Sub)

            If Not CanWePing("1.1.1.1", 3000) Then
                windowObject.Invoke(Sub() MsgBox("No Internet connection detected.", MsgBoxStyle.Information, strMessageBoxTitleText))
            Else
                Try
                    Dim strVersionFromGitHub As String = GetLatestVersionFromTagOnGitHub(strGitHubRepoName, True)

                    If Not String.IsNullOrWhiteSpace(strVersionFromGitHub) Then
                        Dim latestVersionFromGitHub As New Version(strVersionFromGitHub)
                        Dim remoteVersion As String = $"{latestVersionFromGitHub.Major}.{latestVersionFromGitHub.Minor}"
                        Dim strRemoteBuild As String = latestVersionFromGitHub.Build.ToString()

                        If latestVersionFromGitHub.Revision = versionInfo.Revision AndAlso boolShowMessageBox Then
                            Dim page As New TaskDialogPage With {
                                .Caption = "Program Update",
                                .Heading = "You're running the latest version!",
                                .Text = $"Your current version is v{strDisplayVersionString}.{vbCrLf}No update is necessary.",
                                .SizeToContent = True,
                                .Icon = TaskDialogIcon.Information,
                                .Buttons = New TaskDialogButtonCollection From {
                                    TaskDialogButton.OK
                                }
                            }

                            SystemSounds.Asterisk.Play()
                            TaskDialog.ShowDialog(page)
                        ElseIf latestVersionFromGitHub.Revision > versionInfo.Revision Then
                            Dim updateButton As New TaskDialogButton("&Update Now")
                            Dim laterButton As New TaskDialogButton("&Remind Me Later")

                            Dim page As New TaskDialogPage With {
                                .Caption = "Program Update",
                                .Heading = $"A new version of {strProgramName} is available!",
                                .Text = $"Version {remoteVersion} Build {strRemoteBuild}{vbCrLf}{vbCrLf}Would you like to download and install this update?",
                                .SizeToContent = True,
                                .Icon = TaskDialogIcon.Information,
                                .Buttons = New TaskDialogButtonCollection From {
                                    updateButton,
                                    laterButton
                                },
                                .DefaultButton = updateButton
                            }

                            SystemSounds.Exclamation.Play()
                            Dim result As TaskDialogButton = TaskDialog.ShowDialog(page)

                            If result.Text = updateButton.Text Then
                                DownloadAndPerformUpdate()
                            Else
                                windowObject.Invoke(Sub() MsgBox("The update will not be downloaded.", MsgBoxStyle.Information, strMessageBoxTitleText))
                            End If
                        ElseIf latestVersionFromGitHub.Revision < versionInfo.Revision AndAlso boolShowMessageBox Then
                            windowObject.Invoke(Sub() MsgBox("This is weird, you have a version that's newer than what's listed on the web site.", MsgBoxStyle.Information, strMessageBoxTitleText))
                        End If
                    Else
                        If boolShowMessageBox Then windowObject.Invoke(Sub() MsgBox("There was an error checking for updates.", MsgBoxStyle.Information, strMessageBoxTitleText))
                    End If
                Catch ex As Exception
                    ' Ok, we crashed but who cares.
                Finally
                    windowObject.Invoke(Sub()
                                            windowObject.btnCheckForUpdates.Enabled = True
                                        End Sub)
                    windowObject = Nothing
                End Try
            End If
        End Sub
    End Class

    Public Enum VersionPieces As Short
        major = 0
        minor = 1
        build = 2
        revision = 3
    End Enum
End Namespace