
namespace dt_bots.Application.Services.MessageHandler;

public partial class MessageHandlerService : IMessageHandlerService
{
    private readonly ICommandRepository<Customer> _customerRepository;
    private readonly ICommandRepository<Company> _companyRepository;
    private readonly IRedisCacheService _redisService;
    private readonly ISupportApiClientFactory _supportApiClientFactory;
    private readonly ISupportAgentService _supportAgentService;
    private readonly IMenuNavigationFactory _menuNavigationFactory;
    private readonly IFormMessageFlowFactory _formMessageFlowFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MessageHandlerService> _logger;
    private readonly AppSettings _appSettings;

    public MessageHandlerService(ICommandRepository<Customer> customerRepository,
        ICommandRepository<Company> companyRepository,
        IRedisCacheService redisService,
        ISupportApiClientFactory supportApiClientFactory,
        ISupportAgentService supportAgentService,
        IOptions<AppSettings> options,
        IMenuNavigationFactory menuNavigationFactory,
        IFormMessageFlowFactory formMessageFlowFactory,
        IHttpClientFactory httpClientFactory,
        ILogger<MessageHandlerService> logger)
    {
        _customerRepository = customerRepository;
        _companyRepository = companyRepository;
        _redisService = redisService;
        _supportApiClientFactory = supportApiClientFactory;
        _supportAgentService = supportAgentService;
        _menuNavigationFactory = menuNavigationFactory;
        _formMessageFlowFactory = formMessageFlowFactory;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _appSettings = options.Value;
    }
}