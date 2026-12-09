using System.Collections.Generic;

namespace SoftExpertAPI;

public class Configurations
{
    public IDataBase db { get; set; }
    public IFileDownload downloader { get; set; }

    public string db_name = null;

    //usado para gestão de instancias não implementadas na API original do SE, como reativar e retornar instâncias de workflow
    public string baseUrl { get; set; } = string.Empty;
    public string login { get; set; } = string.Empty;
    public string pass { get; set; } = string.Empty;
    public string domain { get; set; } = "SE Suite";

    public string token { get; set; } = string.Empty;

    public Dictionary<string, string> headers { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Quantidade de re-tentativas em respostas HTTP 429 (Too Many Requests) nas chamadas SOAP e dataset-integration.
    /// </summary>
    public int retryCount { get; set; } = 3;

    /// <summary>
    /// Proxy opcional para chamadas HTTP (SOAP, REST e autenticação). Null ou <see cref="ProxySettings.url"/> vazio = sem proxy.
    /// </summary>
    public ProxySettings proxy { get; set; }


    /// <summary>
    /// Timeout para chamadas HTTP (SOAP, REST e autenticação).
    /// </summary>
    public int timeout { get; set; } = 30000;

}
