Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Net.Http.Headers
Imports System.Net.Security
Imports System.Net.Sockets
Imports System.Security.Authentication
Imports System.Security.Cryptography.X509Certificates

' Keeps HttpHelper's synchronous public API while using the supported HTTP transport.
Friend NotInheritable Class ModernHttpRequest
    Private ReadOnly address As Uri
    Private ReadOnly cancellation As New Threading.CancellationTokenSource()
    Private requestBody As Stream
    Private requestBodyPath As String

    Public Sub New(url As String)
        address = New Uri(url)
    End Sub

    Public Property Method As String = "GET"
    Public Property ContentType As String
    Public Property ContentLength As Long
    Public Property Accept As String
    Public Property UserAgent As String
    Public Property Timeout As Integer = 5000
    Public Property KeepAlive As Boolean = True
    Public Property PreAuthenticate As Boolean
    Public Property AutomaticDecompression As DecompressionMethods
    Public Property CookieContainer As CookieContainer
    Public Property Proxy As IWebProxy
    Public ReadOnly Property Headers As New WebHeaderCollection()
    Public Property CapturedCertificate As X509Certificate2

    Public Sub AddRange(firstByte As Short, lastByte As Short)
        Headers(HttpRequestHeader.Range) = $"bytes={firstByte}-{lastByte}"
    End Sub

    Public Function GetRequestStream() As Stream
        If requestBody IsNot Nothing Then Throw New InvalidOperationException("The request body stream has already been opened.")

        If ContentType IsNot Nothing AndAlso ContentType.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase) Then
            requestBodyPath = Path.GetTempFileName()
            requestBody = New FileStream(requestBodyPath, FileMode.Create, FileAccess.Write, FileShare.None)
        Else
            requestBody = New MemoryStream()
        End If

        Return requestBody
    End Function

    Public Sub Abort()
        cancellation.Cancel()
    End Sub

    Public Function GetResponse() As WebResponse
        Dim handler As New HttpClientHandler With {
            .AutomaticDecompression = AutomaticDecompression,
            .PreAuthenticate = PreAuthenticate
        }
        If Proxy IsNot Nothing Then handler.Proxy = Proxy
        If CookieContainer IsNot Nothing Then handler.CookieContainer = CookieContainer

        handler.ServerCertificateCustomValidationCallback = Function(message, certificate, chain, errors)
                                                                 If certificate IsNot Nothing Then
                                                                     CapturedCertificate = X509CertificateLoader.LoadCertificate(certificate.RawData)
                                                                 End If
                                                                 Return errors = SslPolicyErrors.None
                                                             End Function

        Dim client As New HttpClient(handler) With {.Timeout = TimeSpan.FromMilliseconds(Timeout)}
        Dim request As New HttpRequestMessage(New HttpMethod(Method), address)

        Try
            request.Headers.ConnectionClose = Not KeepAlive
            If Not String.IsNullOrWhiteSpace(UserAgent) Then request.Headers.UserAgent.TryParseAdd(UserAgent)
            If Not String.IsNullOrWhiteSpace(Accept) Then request.Headers.Accept.TryParseAdd(Accept)

            If requestBody IsNot Nothing Then
                If requestBodyPath IsNot Nothing Then
                    request.Content = New StreamContent(New FileStream(requestBodyPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                Else
                    request.Content = New ByteArrayContent(DirectCast(requestBody, MemoryStream).ToArray())
                End If
                If Not String.IsNullOrWhiteSpace(ContentType) Then
                    request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(ContentType)
                End If
            End If

            For Each name As String In Headers.AllKeys
                If Not request.Headers.TryAddWithoutValidation(name, Headers(name)) AndAlso request.Content IsNot Nothing Then
                    request.Content.Headers.TryAddWithoutValidation(name, Headers(name))
                End If
            Next

            Dim response As HttpResponseMessage = client.Send(request, HttpCompletionOption.ResponseHeadersRead, cancellation.Token)
            Dim wrappedResponse As New ModernHttpResponse(response, request, client, requestBodyPath)
            If Not response.IsSuccessStatusCode Then
                Dim errorText As String = $"HTTP {(CInt(response.StatusCode))} {response.ReasonPhrase}"
                wrappedResponse.Dispose()
                Throw New WebException(errorText, Nothing, WebExceptionStatus.ProtocolError, wrappedResponse)
            End If
            Return wrappedResponse
        Catch ex As WebException
            Throw
        Catch ex As OperationCanceledException
            request.Dispose()
            client.Dispose()
            DeleteRequestBodyFile()
            Throw New WebException(ex.Message, ex, If(cancellation.IsCancellationRequested, WebExceptionStatus.RequestCanceled, WebExceptionStatus.Timeout), Nothing)
        Catch ex As HttpRequestException
            request.Dispose()
            client.Dispose()
            DeleteRequestBodyFile()
            Dim status As WebExceptionStatus = WebExceptionStatus.ConnectFailure
            If TypeOf ex.InnerException Is AuthenticationException Then
                status = WebExceptionStatus.TrustFailure
            ElseIf TypeOf ex.InnerException Is SocketException AndAlso DirectCast(ex.InnerException, SocketException).SocketErrorCode = SocketError.HostNotFound Then
                status = WebExceptionStatus.NameResolutionFailure
            End If
            Throw New WebException(ex.Message, ex, status, Nothing)
        Catch
            request.Dispose()
            client.Dispose()
            DeleteRequestBodyFile()
            Throw
        End Try
    End Function

    Private Sub DeleteRequestBodyFile()
        If requestBodyPath IsNot Nothing AndAlso File.Exists(requestBodyPath) Then File.Delete(requestBodyPath)
    End Sub
End Class

Friend NotInheritable Class ModernHttpResponse
    Inherits WebResponse

    Private ReadOnly response As HttpResponseMessage
    Private ReadOnly request As HttpRequestMessage
    Private ReadOnly client As HttpClient
    Private ReadOnly requestBodyPath As String
    Private closed As Boolean

    Public Sub New(response As HttpResponseMessage, request As HttpRequestMessage, client As HttpClient, requestBodyPath As String)
        Me.response = response
        Me.request = request
        Me.client = client
        Me.requestBodyPath = requestBodyPath
    End Sub

    Public Overrides Property ContentLength As Long
        Get
            Return response.Content.Headers.ContentLength.GetValueOrDefault(-1)
        End Get
        Set(value As Long)
            Throw New NotSupportedException()
        End Set
    End Property

    Public ReadOnly Property StatusCode As HttpStatusCode
        Get
            Return response.StatusCode
        End Get
    End Property

    Public Overrides Property ContentType As String
        Get
            Return If(response.Content.Headers.ContentType?.ToString(), String.Empty)
        End Get
        Set(value As String)
            Throw New NotSupportedException()
        End Set
    End Property

    Public Overrides ReadOnly Property Headers As WebHeaderCollection
        Get
            Dim result As New WebHeaderCollection()
            For Each pair In response.Headers
                result(pair.Key) = String.Join(", ", pair.Value)
            Next
            For Each pair In response.Content.Headers
                result(pair.Key) = String.Join(", ", pair.Value)
            Next
            Return result
        End Get
    End Property

    Public Overrides Function GetResponseStream() As Stream
        Return response.Content.ReadAsStream()
    End Function

    Public Overrides Sub Close()
        Cleanup()
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then Cleanup()
    End Sub

    Private Sub Cleanup()
        If closed Then Return
        closed = True
        response.Dispose()
        request.Dispose()
        client.Dispose()
        If requestBodyPath IsNot Nothing AndAlso File.Exists(requestBodyPath) Then File.Delete(requestBodyPath)
    End Sub
End Class
