using Autofac.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.WebApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var host = CreateHostBuilder(args).Build();
            // UI-6.47: một dòng cảnh báo các khóa BusinessRules đang dùng mặc định.
            AppDelicare.Services.Ioc.ConfigDefaultsCheck.Warn(Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(host.Services), "Api");
            host.Run();
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .UseServiceProviderFactory(new AutofacServiceProviderFactory())
                // UAT-PREP-1 (D-147 a): cấu hình riêng máy (appsettings.{Môi trường}.local.json – .gitignore), vd tắt mã xác nhận ở localhost dev.
                .ConfigureAppConfiguration((ctx, cfg) => cfg.AddJsonFile($"appsettings.{ctx.HostingEnvironment.EnvironmentName}.local.json", optional: true, reloadOnChange: true))
                // T04: Serilog.AspNetCore 8 chỉ còn UseSerilog trên IHostBuilder (bản trên IWebHostBuilder đã bị bỏ).
                .UseSerilog((hostingContext, loggerConfiguration) => AppDelicare.Services.Ioc.SerilogSetup.Configure(loggerConfiguration, hostingContext.Configuration)) // T48.4: Logging:ConsoleOnly trong Docker
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStartup<Startup>();
                });
    }
}