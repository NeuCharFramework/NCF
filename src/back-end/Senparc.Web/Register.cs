/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: Register.cs
    File description: module registration and initialization logic

    Created by: Senparc - 20241028

    Modified by: Senparc - 20260702
    Change description: v0.11.0-preview2 synchronize changes within the master/main baseline and complete recursive dependency version handling

    Modified by: Senparc - 20260804
    Change description: v0.35.0 Updated module behavior and related support.

    Modified by: Senparc - 20260812
    Change description: Updated module behavior and related support.

    Modified by: Senparc - 20260813
    Change description: v0.36.0 Updated module behavior and related support.

    Modified by: Senparc - 20260822
    Change description: v0.37.0 Updated module behavior and related support.

    Modified by: Senparc - 20261110
    Change description: Updated module behavior and related support.

    Modified by: Senparc - 20261111
    Change description: v0.39.8 Updated module behavior and related support.

    Modified by: Senparc - 20261119
    Change description: v0.39.9 Updated module behavior, localization metadata, and English source comments

    Modified by: Senparc - 20261127
    Change description: v0.39.10 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261129
    Change description: v1.0.1-preview.2 enhance workspace runtime capabilities in NeuChar

    Modified by: Senparc - 20261203
    Change description: v1.0.1-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.1-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/



using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;

using Microsoft.Extensions.DependencyInjection;
using Senparc.Ncf.Core.Security;

using Microsoft.Extensions.Options;

using Senparc.AI.Interfaces;

using Senparc.AI.AgentKernel;

using Senparc.Areas.Admin.Domain.Services;

using Senparc.CO2NET;

using Senparc.CO2NET.AspNet;

using Senparc.Ncf.Core.Models;

using Senparc.Ncf.Core.Localization;

using Senparc.Ncf.XncfBase;

using Senparc.Xncf.AreasBase;

using Senparc.Ncf.Core.EventBus;

using Senparc.Ncf.Utility.Helpers;

using Senparc.Web.Controllers;

using Senparc.Web.Infrastructure.Database;



namespace Senparc.Web

{

    /// <summary>

    /// global registration

    /// </summary>

    public static class Register

    {

        private static System.DateTime StartTime = SystemTime.Now.DateTime;



        public static void AddNcf(this WebApplicationBuilder builder)

        {

            StartTime = SystemTime.Now.DateTime;





            builder.Services.Configure<HostOptions>(options =>

            {

                options.ShutdownTimeout = TimeSpan.FromSeconds(2);

            });



            // Localization baseline for all modules (Web/Admin/Installer/XNCF).

            // Use type-based lookup without ResourcesPath override to match embedded resource names.

            builder.Services.AddNcfLocalization();

            builder.Services.AddSingleton<DatabaseRuntimeStateStore>();

            builder.Services.AddSingleton<DatabaseUpgradeCoordinator>();




            var logMsg = builder.StartWebEngine(new[]
            {
                "Senparc.Areas.Admin",
                "Senparc.Xncf.NeuCharChat"
            });




            Console.WriteLine("============ logMsg =============");

            Console.WriteLine(logMsg);

            Console.WriteLine("============ logMsg END =============");



            #region Legacy section




            var dataProtectionKeysDirectory = Path.Combine(

                builder.Environment.ContentRootPath,

                "App_Data",

                "DataProtection-Keys");

            Directory.CreateDirectory(dataProtectionKeysDirectory);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(
                    dataProtectionKeysDirectory,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            builder.Services.AddDataProtection()
                .SetApplicationName("Senparc.NCF")
                .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysDirectory));

            var postQuantumKeysDirectory = Path.Combine(
                builder.Environment.ContentRootPath,
                "App_Data",
                "PostQuantum-Keys");
            if (MLKem.IsSupported)
            {
                var postQuantumKeys = new FileSystemPostQuantumKeyProvider(postQuantumKeysDirectory);
                using (var currentKey = postQuantumKeys.GetCurrentEncapsulationKey().Key)
                {
                    Console.WriteLine("Post-quantum key ring initialized.");
                }
                builder.Services.AddSingleton<IPostQuantumKeyProvider>(postQuantumKeys);
                Console.WriteLine("Post-quantum secret protection is enabled with ML-KEM-768.");
            }
            else
            {
                Console.WriteLine(
                    "[Security warning] ML-KEM is unavailable on this runtime provider. " +
                    "The system will use legacy v1 protection for new values; existing pqc:v2 values " +
                    "cannot be decrypted until a compatible runtime is installed.");
            }




            // Windows: %LOCALAPPDATA%\ASP.NET\DataProtection-Keys）。


            // builder.Services.AddDataProtection().SetApplicationName("Senparc.NCF");



            #endregion





            var assembliesToScan = AppDomain.CurrentDomain.GetAssemblies()

                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.FullName))

                .Where(a =>

                {

                    var name = a.GetName().Name ?? string.Empty;

                    return name.Contains("Senparc.Xncf.", StringComparison.Ordinal) ||

                           name.Contains("Senparc.Areas.", StringComparison.Ordinal) ||

                           name.Contains(".Xncf.", StringComparison.Ordinal);

                })

                .ToArray();

            

            Console.WriteLine($"EventBus 扫描程序集:");

            foreach (var asm in assembliesToScan)

            {

                Console.WriteLine($"  - {asm.GetName().Name}");

            }

            

            builder.Services.AddSenparcEventBus(

                options =>

                {

                    options.MaxConcurrency = Math.Max(4, Environment.ProcessorCount * 2);

                    options.EnableDuplicateDetection = true;

                    options.RetryOnFailure = true;

                    options.MaxRetryAttempts = 3;

                    options.MaxEventChainDepth = 10;

                    options.EnableCircularReferenceDetection = true;

                },

                assembliesToScan);

            

            Console.WriteLine($"EventBus 已注册，共扫描了 {assembliesToScan.Length} 个程序集");



            #region Legacy section



            // https://github.com/Senparc/Senparc.CO2NET/blob/master/Sample/Senparc.CO2NET.Sample.net7/Startup.cs



            //var services = builder.Services;

            //var mvcBuilder = services.AddMvcCore();

            //services.AddAndInitDynamicApi(mvcBuilder, options =>

            //{

            //    options.DefaultRequestMethod = ApiRequestMethod.Get;

            //    options.BaseApiControllerType = null;

            //    options.CopyCustomAttributes = true;

            //    options.TaskCount = Environment.ProcessorCount * 10;

            //    options.ShowDetailApiLog = true;

            //    options.AdditionalAttributeFunc = null;

            //    options.ForbiddenExternalAccess = false;

            //    options.UseLowerCaseApiName = true;

            //});



            #endregion




            //https://docs.microsoft.com/zh-cn/aspnet/core/host-and-deploy/iis/index?view=aspnetcore-2.1&tabs=aspnetcore2x#supported-operating-systems

            //services.Configure<IISOptions>(options =>

            //{

            //    options.ForwardClientCertificate = false;

            //});




            //services.AddHttpsRedirection(options =>

            //{

            //    options.RedirectStatusCode = StatusCodes.Status307TemporaryRedirect;

            //    options.HttpsPort = 443;

            //});

        }



        public static void UseNcf<TDatabaseConfiguration>(this WebApplication app, bool startBackgroundThreads = true)

            where TDatabaseConfiguration : IDatabaseConfiguration, new()

        {


            app.UseSenparcMvcDI();



            IWebHostEnvironment env = app.Environment;

            IOptions<SenparcSetting> senparcSetting = app.Services.GetService<IOptions<SenparcSetting>>();

            IOptions<SenparcCoreSetting> senparcCoreSetting = app.Services.GetService<IOptions<SenparcCoreSetting>>();



            // start CO2NET global registration，must！


            var registerService = app

                //global registration

                .UseSenparcGlobal(env, senparcSetting.Value, globalRegister =>

                {


                    SetCache(senparcSetting);



                    #region Legacy section


                    globalRegister.RegisterTraceLog(ConfigTraceLog); //configurationTraceLog



                    #endregion

                });



            //XncfModules（must）

            app.UseXncfModules(registerService, startBackgroundThreads: startBackgroundThreads)

               .UseNcfDatabase<TDatabaseConfiguration>();

        }



        /// <summary>
        /// Configures the selected Redis cache provider when the site settings contain
        /// a usable Redis connection string.
        /// </summary>
        /// <param name="senparcSetting">The options containing the Redis configuration.</param>

        private static void SetCache(IOptions<SenparcSetting> senparcSetting)

        {

            if (UseRedis(senparcSetting.Value, out string redisConfigurationStr))
            {

                /* description：





                 */

                Senparc.CO2NET.Cache.CsRedis.Register.SetConfigurationOption(redisConfigurationStr);




                Senparc.CO2NET.Cache.CsRedis.Register.UseKeyValueRedisNow();
                /*Senparc.CO2NET.Cache.CsRedis.Register.UseHashRedisNow();*/



                //CacheStrategyFactory.RegisterObjectCacheStrategy(() => RedisObjectCacheStrategy.Instance);//key-value pair

                //CacheStrategyFactory.RegisterObjectCacheStrategy(() => RedisHashSetObjectCacheStrategy.Instance);//HashSet

            }


        }



        /// <summary>
        /// Writes the localized startup-ready marker, start timestamp, and elapsed time
        /// through the NCF version manager.
        /// </summary>
        /// <param name="app">The web application whose startup has completed.</param>

        public static void ShowSuccessTip(this WebApplication app)

        {

            //output the startup success marker

            var ready = "";
            var startedAt = "";
            var elapsed = "";

            GlobalCulture.Create()
                .SetEnglish(() =>
                {
                    ready = "Startup is ready";
                    startedAt = "Started at: ";
                    elapsed = "Elapsed: ";
                })
                .SetChinese(() =>
                {
                    ready = "启动工作准备就绪";
                    startedAt = "启动时间：";
                    elapsed = "用时：";
                })
                .InvokeDefault();

            Senparc.Ncf.Core.VersionManager.ShowSuccessTip($"\t\t{ready}\r\n\t\t{startedAt}{StartTime:yyyy-MM-dd HH:mm:ss}\r\n\t\t{elapsed}{SystemTime.NowDiff(StartTime).TotalSeconds} s");

        }



        /// <summary>
        /// Determines whether Redis is enabled and returns the configured connection string.
        /// Template placeholder values are treated as disabled configuration.
        /// </summary>
        /// <param name="senparcSetting">The site cache settings.</param>
        /// <param name="redisConfigurationStr">Receives the configured Redis connection string.</param>
        /// <returns><see langword="true"/> when a non-empty non-placeholder Redis configuration is present.</returns>

        internal static bool UseRedis(SenparcSetting senparcSetting, out string redisConfigurationStr)

        {

            redisConfigurationStr = senparcSetting.Cache_Redis_Configuration;

            var useRedis = !string.IsNullOrEmpty(redisConfigurationStr) && redisConfigurationStr != "#{Cache_Redis_Configuration}#"/*default value; disabled*/;

            return useRedis;

        }



        /// <summary>
        /// Registers the trace-log configuration used by the web application.
        /// </summary>

        private static void ConfigTraceLog()

        {





            Senparc.CO2NET.Trace.SenparcTrace.SendCustomLog("系统日志",

                "NeuCharFramework 系统启动");



            Senparc.CO2NET.Trace.SenparcTrace.OnLogFunc = () =>

            {


            };

        }



    }

}

