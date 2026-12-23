using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Web;
using System.Threading;
using System.Xml;

namespace SoftExpertAPI;

public abstract class SoftExpertBaseAPI
{
    protected string _uriModule = null;
    protected readonly HttpClient _restClient;
    protected readonly HttpClient _dataSetClient;
    private readonly HttpMessageHandler _httpHandler;

    protected IFileDownload _downloader = null;
    protected Configurations _configs = null;
    private readonly int _retryCount;



    //usado para gestão de instancias não implementadas na API original do SE, como reativar e retornar instâncias de workflow
    public string _login { get; private set; } = string.Empty;
    public string _pass { get; private set; } = string.Empty;
    public string _domain { get; private set; } = string.Empty;



    /// <summary>
    /// Construtor. Necessário passar a URL completa do ambiente do SE e os headers. Header Authorization é necessário
    /// </summary>
    /// <param name="url">URL completa do ambiente. Ex.: https://se.example.com.br</param>
    /// <param name="headers">Passar os headers a serem enviados na requisição. Não esqueça do header Authorization</param>
    /// <param name="db">Classe concreta que implemente a inteface SoftExpertAPI.Interfaces.IDataBase</param>
    public SoftExpertBaseAPI(Configurations configs)
    {
        _httpHandler = SoftExpertHttpHandlerFactory.Create(configs);
        _configs = configs;
        _restClient = new HttpClient(_httpHandler, disposeHandler: false);
        _restClient.Timeout = TimeSpan.FromMilliseconds(configs.timeout);
        var uri = new Uri(configs.baseUrl);
        _restClient.BaseAddress = uri;
        _restClient.DefaultRequestHeaders.Add("Host", uri.Host);
        

        //headers e authorization
        if (configs.headers.Count() > 0)
        {
            foreach (var head in configs.headers)
            {
                _restClient.DefaultRequestHeaders.Add(head.Key, head.Value);
            }
        }
        if (configs.token != string.Empty)
        {
            _restClient.DefaultRequestHeaders.Add("Authorization", configs.token);
        }
        else
        {
            try
            {
                string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{configs.domain}\\{configs.login}:{configs.pass}"));
                _restClient.DefaultRequestHeaders.Add("Authorization", $"Basic {base64}");
            }
            catch (System.Exception)
            {
                throw new Exception("Necessário passar via configs login, senha e domain, ou passar o token do usuário");
            }

        }

        if (configs.downloader != null)
        {
            _downloader = configs.downloader;
        }


        _login = configs.login;
        _pass = configs.pass;
        _domain = configs.domain;
        _retryCount = configs.retryCount < 0 ? 0 : configs.retryCount;
        SetUriModule();


        if (configs.token == string.Empty)
        {
            throw new Exception("Necessário informar o 'token' para esta API. Gere o token nas configurações do seu usuário no SE");
        }
        _dataSetClient = new HttpClient(_httpHandler, disposeHandler: false);
        _dataSetClient.BaseAddress = uri;
        _dataSetClient.DefaultRequestHeaders.Add("Authorization", configs.token);

    }



    protected virtual void SetUriModule()
    {
        throw new NotImplementedException("Atribuir a propriedade _uriModule");
    }




    protected JsonNode Parse(string xml)
    {
        XmlDocument doc = new XmlDocument();
        doc.LoadXml(xml);
        string json = XmlToJsonConverter.Serialize(doc);
        return JsonNode.Parse(json);
    }

    private void WaitBeforeHttpRetry(int attempt)
    {
        if (attempt > 0)
        {
            Thread.Sleep(Random.Shared.Next(1000, 10001));
        }
    }

    private bool ShouldRetryHttp429(System.Net.HttpStatusCode statusCode, int attempt)
    {
        return statusCode == System.Net.HttpStatusCode.TooManyRequests && attempt < _retryCount;
    }

    private JsonNode ParseSoapResponseBody(string body_response, string function)
    {
        if (body_response == null || body_response == "")
        {
            throw new SoftExpertException("Resposta vazia do servidor");
        }

        var json = Parse(body_response);

        var se_response = json.SelectToken("SOAP-ENV:Envelope")
                            .SelectToken("SOAP-ENV:Body")
                            .SelectToken($"{function}Response");
        string detail = string.Empty;
        try
        {
            var status = se_response.SelectToken("Status").GetScalarString();
            var code = se_response.SelectToken("Code").GetScalarString();
            var returns = se_response.SelectToken("return").GetScalarString();
            detail = se_response.SelectToken("Detail").GetScalarString();
            if (status is not null && status == "FAILURE")
            {
                var error = new SoftExpertException(se_response.SelectToken("Detail").GetScalarString(), int.Parse(code));
                error.setResponseReceived(body_response);
                throw error;
            }
            if (returns is not null && (returns.Contains("Impossible to find user") || returns.Contains("Usuário não encontrado")))
            {
                var error = new SoftExpertException(returns);
                error.setResponseReceived(body_response);
                detail = returns; //injeta o erro no detail para ser capturado no exception
                throw error;
            }
            return se_response;
        }
        catch (System.Exception)
        {
            try
            {
                var returno = se_response.SelectToken("return").GetScalarString();
                if (returno != "1")
                {
                    var error = new SoftExpertException(returno);
                    error.setResponseReceived(body_response);
                    throw error;
                }
                return se_response;
            }
            catch (System.Exception)
            {
                var returno = se_response.SelectToken("Detail").GetScalarString();
                var error = new SoftExpertException(detail);
                error.setResponseReceived(body_response);
                throw error;
            }
        }
    }

    [DoesNotReturn]
    private void ThrowSoapHttpError(HttpResponseMessage response)
    {
        if (response.ReasonPhrase != "")
        {
            throw new Exception(response.ReasonPhrase);
        }
        if (response.StatusCode != 0)
        {
            throw new SoftExpertException($"{_restClient.BaseAddress.AbsoluteUri} respondeu {response.StatusCode}");
        }
        throw new Exception($"Falha ao conectar ao servidor {_restClient.BaseAddress.AbsoluteUri}");
    }


    protected JsonNode SendRequestSOAP(string function, string xmlbody, string urimodule = null, string soapUrn = "workflow")
    {
        try
        {
            string uri = urimodule is null ? _uriModule : urimodule;
            string trimmedBody = xmlbody.Trim();
            HttpResponseMessage response = null;
            try
            {
                for (int attempt = 0; attempt <= _retryCount; attempt++)
                {
                    WaitBeforeHttpRetry(attempt);

                    using var request = new HttpRequestMessage(HttpMethod.Post, uri);
                    request.Headers.Add("SOAPAction", $"urn:{soapUrn}#{function}");
                    request.Content = new StringContent(trimmedBody, Encoding.UTF8, "text/xml");

                    response?.Dispose();
                    response = _restClient.SendAsync(request).Result;

                    if (response.IsSuccessStatusCode)
                    {
                        string body_response = response.Content.ReadAsStringAsync().Result;
                        return ParseSoapResponseBody(body_response, function);
                    }

                    if (!ShouldRetryHttp429(response.StatusCode, attempt))
                    {
                        break;
                    }
                }

                ThrowSoapHttpError(response);
            }
            finally
            {
                response?.Dispose();
            }
        }
        catch (SoftExpertException error)
        {
            error.setRequestSent(xmlbody);
            throw error;
        }
        catch (Exception)
        {
            throw;
        }

        throw new InvalidOperationException("Unreachable SOAP response path.");
    }


    /// <summary>
    /// Envia uma requisição HTTP e devolve o corpo bruto da resposta.
    /// Lança SoftExpertException quando a resposta não é sucesso.
    /// </summary>
    protected string SendRequestHttp(HttpRequestMessage request, string errorMessage = null, HttpClient client = null)
    {
        client ??= _restClient;

        HttpResponseMessage response = client.SendAsync(request).Result;
        string body = response.Content.ReadAsStringAsync().Result ?? string.Empty;

        if (!response.IsSuccessStatusCode)
        {
            string message = errorMessage
                ?? (string.IsNullOrWhiteSpace(response.ReasonPhrase)
                    ? $"{client.BaseAddress?.AbsoluteUri} respondeu {(int)response.StatusCode}"
                    : response.ReasonPhrase);

            var error = new SoftExpertException($"{message} (HTTP {(int)response.StatusCode} {response.StatusCode})", (int)response.StatusCode);
            error.setResponseReceived(body);
            throw error;
        }

        return body;
    }


    protected List<T> SendRequestRest_DataSet<T>(string idDataSet, Dictionary<string, string> parameters = null, string query = null)
    {
        string jsonBody = string.Empty;
        if (parameters != null)
        {
            jsonBody = JsonSerializer.Serialize(parameters, SoftExpertJsonOptions.Default);
        }

        string stringQuery = string.Empty;
        if (query != null)
        {
            stringQuery = $"O conjunto de dados '{idDataSet}' deve possuir a query a seguir: {query}";
        }

        HttpResponseMessage response = null;
        try
        {
            for (int attempt = 0; attempt <= _retryCount; attempt++)
            {
                WaitBeforeHttpRetry(attempt);

                using var request = new HttpRequestMessage(HttpMethod.Post, "/apigateway/v1/dataset-integration/" + idDataSet);
                request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                response?.Dispose();
                response = _dataSetClient.SendAsync(request).Result;

                if (response.IsSuccessStatusCode)
                {
                    string responseBody = response.Content.ReadAsStringAsync().Result;
                    return JsonSerializer.Deserialize<List<T>>(responseBody, SoftExpertJsonOptions.DataSet) ?? new List<T>();
                }

                if (!ShouldRetryHttp429(response.StatusCode, attempt))
                {
                    break;
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                switch (response.StatusCode)
                {
                    case System.Net.HttpStatusCode.NotFound:
                        throw new Exception($"O conjunto de dados '{idDataSet}' não foi encontrado. Certifique-se de que o conjunto de dados existe e está configurado corretamente. {stringQuery}");

                    case System.Net.HttpStatusCode.Forbidden:
                        throw new Exception($"O conjunto de dados '{idDataSet}' está acessível apenas para usuários internos (erro 403 Forbidden). Cheque a segurança do conjunto de dados e certifique-se de que o token de autenticação está correto");

                    case System.Net.HttpStatusCode.Unauthorized:
                        throw new Exception($"O conjunto de dados '{idDataSet}' não está acessível (erro 401 Unauthorized). Cheque a segurança do conjunto de dados e certifique-se de que o token de autenticação está correto.");

                    case System.Net.HttpStatusCode.BadRequest:
                        throw new Exception($"O conjunto de dados '{idDataSet}'. Certifique-se de que o SQL está correto e se todos os parametros exigidos foram passados corretamente.");

                    case System.Net.HttpStatusCode.InternalServerError:
                        throw new Exception($"O conjunto de dados '{idDataSet}' respondeu com status 500 Internal Server Error.");

                    case System.Net.HttpStatusCode.ServiceUnavailable:
                        throw new Exception($"O conjunto de dados '{idDataSet}' respondeu com status 503 Service Unavailable.");

                    case System.Net.HttpStatusCode.TooManyRequests:
                        throw new Exception($"O conjunto de dados '{idDataSet}' respondeu com status 429 TooManyRequests. Tente novamente daqqui alguns instantes.");

                    default:
                        throw new SoftExpertException($"Houve um problema ao consultar o conjunto de dados '{idDataSet}'. API do SE respondeu com status {(int)response.StatusCode} {response.StatusCode}. Certifique-se de que o conjunto de dados existe e está configurado corretamente. {stringQuery}");
                }
            }

            throw new SoftExpertException($"Houve um problema ao consultar o conjunto de dados '{idDataSet}'. Certifique-se de que o conjunto de dados existe e está configurado corretamente. {stringQuery}");
        }
        finally
        {
            response?.Dispose();
        }
    }



    protected string se_authentication_token { get; private set; } = null;
    public string jwt_token { get; private set; } = null;


    public string test_token_method1()
    {
        if (se_authentication_token == null || jwt_token == null)
            return string.Empty;
        
        HttpRequestMessage validation = new HttpRequestMessage(HttpMethod.Get, "/katana/chartengine/configuration");
        validation.Headers.Add("Authorization", jwt_token);

        using (HttpClient client = new HttpClient(_httpHandler, disposeHandler: false))
        {
            client.Timeout = TimeSpan.FromMilliseconds(_configs.timeout);
            client.BaseAddress = new Uri(_restClient.BaseAddress.ToString());

            HttpResponseMessage response = client.SendAsync(validation).Result;
            if (response.IsSuccessStatusCode)
                return se_authentication_token;
        }
        return string.Empty;
    }

    public string test_token_method2()
    {
        if (se_authentication_token == null)
            return string.Empty;
        
        HttpRequestMessage validation = new HttpRequestMessage(HttpMethod.Get, "/se/v16780/workflow/wf_gen_instance/wf_gen_instance_executor_action.php");
        validation.Headers.Add("Cookie", $"se-authentication-token={se_authentication_token}");

        using (HttpClient client = new HttpClient(_httpHandler, disposeHandler: false))
        {
            client.Timeout = TimeSpan.FromMilliseconds(_configs.timeout);
            client.BaseAddress = new Uri(_restClient.BaseAddress.ToString());

            HttpResponseMessage response = client.SendAsync(validation).Result;
            if (!response.IsSuccessStatusCode)
                return string.Empty;

            string responseBody = response.Content.ReadAsStringAsync().Result;
            if (responseBody.Length > 350 && responseBody.Contains("html-error")) //tela de erro do SE
                return string.Empty;

            return se_authentication_token; //o token atual ainda é valido em tempo de expiração e no backend do SE
        }
    }

    public string GetToken()
    {
        //testa o token. Se válido, então retorna o token, senao, gera um novo token
        string token = test_token_method1();
        if (token != string.Empty)
            return token;

        token = test_token_method2();
        if (token != string.Empty)
            return token;
        

        //Console.WriteLine($"Renewal token process has started. Now: {DateTime.Now}");

        if (_login == null || _pass == null || _domain == null)
        {
            throw new Exception("Adicione o login, pass e domain na injeção de dependendias do objeto SoftExpertWorkflowApi");
        }


        const int tokenLoginMaxAttempts = 3;
        const int tokenLoginRetryDelayMs = 3000;

        var loginHeaders = new Dictionary<string, string>
        {
            { "Accept", "*/*" },
            { "Accept-Language", "pt-BR,pt;q=0.9,en-US;q=0.8,en;q=0.7" },
            { "Connection", "keep-alive" },
            { "Content-Type", "application/x-www-form-urlencoded; charset=UTF-8" },
            { "Origin", _restClient.BaseAddress.ToString() },
            { "Referer", $"{_restClient.BaseAddress.ToString()}softexpert/selogin" }
        };

        string jsonBody = JsonSerializer.Serialize(new
        {
            AuthenticationParameter = new
            {
                language = 2,
                hashGUID = (string)null,
                domain = _domain,
                accessType = "DESKTOP",
                login = _login,
                password = _pass,
                //externalUser = false,
                logout = false
            }
        }, SoftExpertJsonOptions.Default);
        string urlEncodedBody = $"json={HttpUtility.UrlEncode(jsonBody)}";

        using (HttpClient client = new HttpClient(_httpHandler, disposeHandler: false))
        {
            client.Timeout = TimeSpan.FromMilliseconds(_configs.timeout);
            client.BaseAddress = new Uri(_restClient.BaseAddress.ToString());

            HttpResponseMessage response = null;
            try
            {
                for (int attempt = 0; attempt < tokenLoginMaxAttempts; attempt++)
                {
                    if (attempt > 0)
                    {
                        Thread.Sleep(tokenLoginRetryDelayMs);
                    }

                    using var request = new HttpRequestMessage(HttpMethod.Post, "/softexpert/selogin");
                    foreach (var header in loginHeaders)
                    {
                        request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                    }
                    request.Content = new StringContent(urlEncodedBody, Encoding.UTF8, "application/x-www-form-urlencoded");

                    response?.Dispose();
                    response = client.SendAsync(request).Result;
                    if (!response.IsSuccessStatusCode)
                    {
                        Console.WriteLine();
                    }

                    if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                    {
                        var forbiddenError = new SoftExpertException("Houve um erro ao obter o token de acesso no momento de realizar login com o usuário externo. StatusCode: {response.StatusCode}");
                        forbiddenError.setRequestSent<HttpRequestMessage>(request);
                        forbiddenError.setResponseReceived<HttpResponseMessage>(response);
                        throw forbiddenError;
                    }

                    IEnumerable<string> cookies;
                    if (response.Headers.TryGetValues("Set-Cookie", out cookies))
                    {
                        var plLine = cookies.FirstOrDefault(part => part.Trim().StartsWith("se-authentication-token=") || part.Trim().StartsWith("pl="));
                        var ktLine = cookies.FirstOrDefault(part => part.Trim().StartsWith("kt="));

                        var authToken = plLine.Split(';')
                                                .FirstOrDefault()
                                                .Split('=').Last();
                        var jwt = ktLine.Split(';')
                                                .FirstOrDefault()
                                                .Split('=').Last();

                        DateTime? jwtExpire = SoftExpertJwtExpiration.TryGetExpirationLocal(jwt);
                        Console.WriteLine($"Renewal token process has finished. Now: {DateTime.Now}, JwtExpFromPayload: {jwtExpire.HasValue}");

                        if (authToken != null)
                        {
                            se_authentication_token = authToken;
                            jwt_token = jwt;
                            return se_authentication_token;
                        }

                        throw new Exception("se-authentication-token não encontrado nos cookies");
                    }

                    if (attempt == tokenLoginMaxAttempts - 1)
                    {
                        var error = new SoftExpertException("Nenhum cookie encontrado na resposta");
                        error.setRequestSent<HttpRequestMessage>(request);
                        string responseBody = response.Content.ReadAsStringAsync().Result;
                        string responseString = JsonSerializer.Serialize(new { responseBody = responseBody }, SoftExpertJsonOptions.Default);
                        error.setResponseReceived<string>($"{responseString}{Environment.NewLine}{responseBody}");
                        error.setResponseReceived<string>(response.Content.ReadAsStringAsync().Result);
                        throw error;
                    }
                }
            }
            finally
            {
                response?.Dispose();
            }
        }

        throw new InvalidOperationException("Unreachable token login path.");
    }
    
    protected string SanitizeString(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        // 1. Normaliza para decompor acentos (ex: Á -> A + ́ )
        string normalized = input.Normalize(NormalizationForm.FormD);

        // 2. Remove marcas de acento (NonSpacingMark)
        var sb = new StringBuilder();
        foreach (char c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        string noAccents = sb.ToString().Normalize(NormalizationForm.FormC);

        // 3. Regex para manter apenas [A-Za-z0-9.:, espaço]
        string sanitized = Regex.Replace(noAccents, @"[^A-Za-z0-9\.\:\, ]", "");

        return sanitized;
    }

}

