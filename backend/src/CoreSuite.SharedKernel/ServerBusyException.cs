namespace CoreSuite.SharedKernel;

/// <summary>A shared resource of the process stayed taken for too long: the request is fine and can be sent again (503).</summary>
public sealed class ServerBusyException : Exception
{
    public ServerBusyException()
        : base("The server was busy.")
    {
    }

    public ServerBusyException(string message)
        : base(message)
    {
    }

    public ServerBusyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
