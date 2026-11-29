namespace Anoa.Connectors;

public class RouterConnectorException : Exception
{
    public RouterConnectorException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>The router rejected the credentials.</summary>
public class RouterAuthenticationException(string message, Exception? inner = null)
    : RouterConnectorException(message, inner);

/// <summary>The router could not be reached (network error or timeout).</summary>
public class RouterUnreachableException(string message, Exception? inner = null)
    : RouterConnectorException(message, inner);

/// <summary>The router ended the session, for example after a timeout or because someone else logged in.</summary>
public class RouterSessionLostException(string message, Exception? inner = null)
    : RouterConnectorException(message, inner);

/// <summary>The router answered with something the connector does not understand (e.g. after a firmware update).</summary>
public class RouterProtocolException(string message, Exception? inner = null)
    : RouterConnectorException(message, inner);
