namespace dt_bots.Application;

public class AppSettings
{
    public required (string AppName, string Abbr) MicroserviceInfo { get; init; }
    public string[] AllowOrigins { get; set; } = [];
    public ConnectionStrings ConnectionStrings { get; set; } = new();
    public RabbitMqOptions RabbitMq { get; set; } = new();
    public MicroservicesSettings Microservices { get; set; }
    public ProxySettings Proxy { get; set; }
    public string SocketUrl { get; set; }
    public bool DebugMode { get; set; }
}

public class ProxySettings
{
    public bool Enabled { get; set; }
    public string Url { get; set; }
    public int Port { get; set; }
    public string Username { get; set; }
    public string Password { get; set; }
}
public class ConnectionStrings
{
    public string DefaultConnection { get; set; } = string.Empty;
    public string ReadOnlyConnection { get; set; } = string.Empty;
    public string Redis { get; set; } = string.Empty;
}
public class RabbitMqOptions
{
    public string Host { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
public class MicroservicesSettings
{
    public SupportApiClientSettings? SupportApiClient { get; set; }
}
public class SupportApiClientSettings
{
    public string BaseUrl { get; set; }
    public EndpointGroup Attachment { get; set; }
    public EndpointGroup Chat { get; set; }
    public EndpointGroup Faq { get; set; }
    public EndpointGroup KnowledgeBase { get; set; }
    public EndpointGroup Settings { get; set; }
}
public class EndpointGroup
{
    public Dictionary<string, EndpointDetails> Endpoints { get; set; }

    public EndpointDetails Upload { get; set; }
    public EndpointDetails CreateRoom { get; set; }
    public EndpointDetails GetHistory { get; set; }
    public EndpointDetails DeleteRoom { get; set; }
    public EndpointDetails GetStatus { get; set; }
    public EndpointDetails List { get; set; }
    public EndpointDetails GetDetailsByBaseId { get; set; }
    public EndpointDetails GetDetail { get; set; }
    public EndpointDetails GetSettings { get; set; }
}
public class EndpointDetails
{
    public string Method { get; set; }
    public string Path { get; set; }
}