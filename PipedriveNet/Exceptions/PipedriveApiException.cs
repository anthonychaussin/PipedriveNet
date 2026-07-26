namespace PipedriveNet.Exceptions;

/// <summary>
/// Thrown when the Pipedrive API or OAuth token endpoint returns an error response.
/// </summary>
public sealed class PipedriveApiException : Exception
{
    public PipedriveApiException(
        string message,
        int statusCode,
        string? responseBody = null,
        string? errorCode = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
        ErrorCode = errorCode;
    }

    public int StatusCode { get; }

    public string? ResponseBody { get; }

    public string? ErrorCode { get; }
}
