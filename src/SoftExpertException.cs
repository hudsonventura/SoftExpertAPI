using System;
using System.Text.Json;

namespace SoftExpertAPI;

public class SoftExpertException : Exception
{
    public new string Message { get; private set; }
    public new int Code { get; private set; }
    public SoftExpertResponse Response { get; private set; }

    /// <summary>
    /// Request sent to the SoftExpert API
    /// </summary>
    public string RequestSent { get; protected set; }

    /// <summary>
    /// Response received from the SoftExpert API
    /// </summary>
    public string ResponseReceived { get; protected set; }

    public SoftExpertException(string message, int code = 0, SoftExpertResponse RetornoSE = null) : base(message)
    {
        Message = message;
        Response = RetornoSE;
        Code = code;
    }

    internal void setRequestSent(string xml)
    {
        RequestSent = xml;
    }

    internal void setRequestSent<T>(T obj)
    {
        string json = JsonSerializer.Serialize(obj);
        RequestSent = json;
    }

    internal void setResponseReceived(string xml)
    {
        ResponseReceived = xml;
    }

    internal void setResponseReceived<T>(T obj)
    {
        string json = JsonSerializer.Serialize(obj);
        ResponseReceived = json;
    }
}
