using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Mapping;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Services.Ioc
{
    /// <summary>
    /// T23 (D-48): phần cấu hình dùng chung giữa AppDelicare.WebApi và AppDelicare.Job – cấu hình tĩnh cho lớp cũ, IClock, các Options nghiệp vụ,
    /// DbContext, AutoMapper. Phần riêng của web (JWT, CORS, Swagger, health check) vẫn ở WebApi/Startup.
    /// </summary>
    public static class ServiceRegistration
    {
        /// <param name="contentRootPath">Thư mục gốc của ứng dụng – đường dẫn tương đối của <c>DocumentStorage:RootPath</c> tính từ đây.</param>
        public static IServiceCollection AddDelicareCore(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
        {
            // Cho các lớp cũ đọc cấu hình tĩnh (DapperRepository, UnitOfWork) thấy cả user-secrets / biến môi trường.
            AppDelicare.Model.Common.ConfigurationCommon.Initialize(configuration);
            services.AddHttpContextAccessor();
            services.AddMemoryCache();
            // T45R: IClock, BusinessRules, quyền ở tầng cũ.
            services.Configure<BusinessRulesOptions>(configuration.GetSection(BusinessRulesOptions.Section));
            // HR-ACC-1.3 (D-82 i): dự phòng đoán nhân viên cũ 1 bản phát hành – tắt bằng BusinessRules:Hr:LegacyEmployeeMatch = false.
            AppDelicare.Services.Implement.Identity.PersonLink.LegacyMatch = configuration.GetValue(BusinessRulesOptions.Section + ":Hr:LegacyEmployeeMatch", true);
            services.AddSingleton<IClock, SystemClock>();
            services.Configure<PermissionOptions>(configuration.GetSection(PermissionOptions.Section));
            services.Configure<ReferenceListsOptions>(configuration.GetSection(ReferenceListsOptions.Section)); // T45B.5
            services.Configure<MisaOptions>(configuration.GetSection(MisaOptions.Section)); // ACC-1 (D-131 c): Integration:Misa
            services.AddOptions<AgentOptions>().Bind(configuration.GetSection(AgentOptions.Section)) // AI-2 (D-133): Trợ lý AI – công tắc, giới hạn
                .PostConfigure<IServiceProvider>((o, sp) =>
                {
                    // AGENT-SUB-1: gói subscription chỉ dùng trên máy dev (Development + cầu nối localhost); máy chủ test / production luôn API key.
                    // Host không có IHostEnvironment (job host) → biến môi trường; không xác định → coi như Production (ApiKey).
                    string envName = (sp.GetService(typeof(Microsoft.Extensions.Hosting.IHostEnvironment)) as Microsoft.Extensions.Hosting.IHostEnvironment)?.EnvironmentName
                        ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
                    if (AgentModelAccess.Normalize(o, envName) is { } why)
                    {
                        Serilog.Log.Warning("[Agent] Agent:ModelAccess = Subscription bị bỏ qua ({Why}) – dùng ApiKey", why);
                    }
                });
            services.Configure<PurchasePlanOptions>(configuration.GetSection(PurchasePlanOptions.Section)); // UI-6.51 (D-137): kế hoạch mua tự động
            // BE2.7: tệp đính kèm lưu NGOÀI wwwroot; đường dẫn tương đối tính từ ContentRoot (Docker / IIS: gắn volume / thư mục có quyền ghi – deploy/README.md).
            services.AddOptions<DocumentStorageOptions>()
                .Bind(configuration.GetSection(DocumentStorageOptions.Section))
                .PostConfigure(o =>
                {
                    string root = string.IsNullOrWhiteSpace(o.RootPath) ? "App_Data/DocumentFiles" : o.RootPath;
                    o.RootPath = Path.GetFullPath(Path.IsPathRooted(root) ? root : Path.Combine(contentRootPath, root));
                });
            // AI-5 (D-133): kho tri thức markdown – đường dẫn tương đối tính từ ContentRoot (Docker: volume knowledge).
            services.AddOptions<KnowledgeOptions>()
                .Bind(configuration.GetSection(KnowledgeOptions.Section))
                .PostConfigure(o =>
                {
                    string root = string.IsNullOrWhiteSpace(o.VaultPath) ? "App_Data/Knowledge" : o.VaultPath;
                    o.VaultPath = Path.GetFullPath(Path.IsPathRooted(root) ? root : Path.Combine(contentRootPath, root));
                });
            // AI-19 (D-06): Zalo OA khách hàng – bí mật chỉ ở biến môi trường (Zalo__AppSecret, Zalo__RefreshToken).
            services.AddOptions<ZaloOptions>().Bind(configuration.GetSection(ZaloOptions.Section));
            // CUST-1.A (D-205 i): tra cứu MST – bản stub, mặc định tắt (CONFIG_KEYS).
            services.AddOptions<TaxCodeLookupOptions>().Bind(configuration.GetSection(TaxCodeLookupOptions.Section));
            // CUST-1.B (D-205 k, Q3): nhập khách hàng – giới hạn + kho tạm / hàng đợi nền (singleton, worker ở WebApi).
            services.AddOptions<MasterImportOptions>().Bind(configuration.GetSection(MasterImportOptions.Section)); // NAP-1 (D-223)
            services.AddOptions<CustomerImportOptions>().Bind(configuration.GetSection(CustomerImportOptions.Section));
            services.AddSingleton<AppDelicare.Services.Implement.CustomerImportStore>();
            services.AddSingleton<AppDelicare.Services.Implement.Agent.AssistantFileStore>(); // AI-29.1 (D-216): tệp trợ lý phân tích – thư mục api-docs dùng chung
            services.AddScoped<IReferenceGuard, ReferenceGuard>();
            // BE3.2: cảm biến IoT (Iot:ApiKeys là bí mật – biến môi trường / user-secrets).
            services.Configure<IotOptions>(configuration.GetSection(IotOptions.Section));
            // BOT-1.1 (D-62): kênh tin nhắn (khóa client Clients:<code>:KeyHash đọc thẳng IConfiguration ở ClientKeyFilter).
            services.Configure<MessagingOptions>(configuration.GetSection(MessagingOptions.Section));
            services.Configure<FirebaseOptions>(configuration.GetSection(FirebaseOptions.Section)); // PUSH-1 (D-208 f): đẩy thông báo kênh WEB qua Firebase
            services.AddDbContext<DatabaseContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString(ConnectionHelper.DatabaseName.MainConnectionString.ToString())));
            var mapperConfiguration = new MapperConfiguration(x =>
            {
                x.AddProfile(new AutoMapperConfiguraion());
                x.AddProfile(new AutoMapperCustomConfiguraion());
                x.AddProfile(new AutoMapperGeneratedProfile()); // T05: CodeGen
            });
            services.AddSingleton(mapperConfiguration.CreateMapper());
            return services;
        }
    }
}
