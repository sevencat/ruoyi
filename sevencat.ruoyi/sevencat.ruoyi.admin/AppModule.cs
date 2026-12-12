using System.Text.Json;
using System.Text.Json.Serialization;
using FreeSql;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.FileProviders;
using Quartz;
using QuartzBox;
using QuartzBox.Freesql;
using Scalar.AspNetCore;
using sevencat.ruoyi.config.impl;
using sevencat.ruoyi.config.properties;
using sevencat.ruoyi.sys.log;
using sevencat.ruoyi.web;

namespace sevencat.ruoyi;

/// <summary>
/// Web 宿主的服务注册与请求管道装配。
/// </summary>
public static class AppModule
{
	private static readonly NLog.Logger Log = NLog.LogManager.GetCurrentClassLogger();

	/// <summary>
	/// 注册 Microsoft.Extensions.DependencyInjection 服务。
	/// SharpBoot 宿主会把这些注册并入同一个 IoC 容器，因此控制器可以直接注入 <c>[Component]</c> 组件。
	/// </summary>
	/// <param name="services">宿主服务集合。</param>
	/// <param name="env">宿主环境。</param>
	/// <param name="config">宿主配置（Quartz 的持久化需要用到数据库连接串）。</param>
	public static void ConfigServices(IServiceCollection services, IWebHostEnvironment env, IConfiguration config)
	{
		//重要:如果不同时注册这两个环境抽象，AddControllersAsServices 解析控制器时会失败
		services.AddSingleton<IWebHostEnvironment>(env);
		services.AddSingleton<IHostEnvironment>(env);

		var mvcBuilder = services.AddControllers();
		// 业务控制器全在 sys / common 程序集里，而 MVC 默认只把入口程序集（admin）当作 ApplicationPart，
		// 不显式登记这两个程序集的话 /api/** 一律 404 —— AddControllersAsServices 只管控制器的激活方式，不管发现。
		mvcBuilder.AddApplicationPart(typeof(sevencat.ruoyi.sys.SysModule).Assembly)
			.AddApplicationPart(typeof(sevencat.ruoyi.common.CommonModule).Assembly);
		mvcBuilder.AddControllersAsServices().AddJsonOptions((opts) =>
		{
			//这个是缺省的web配置
			opts.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
			opts.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
			opts.JsonSerializerOptions.NumberHandling = JsonNumberHandling.AllowReadingFromString;

			//这个主要是雪花id是long,造成的
			opts.JsonSerializerOptions.Converters.Add(new LongToStringConverter());
			// 时间统一格式化为 "yyyy-MM-dd HH:mm:ss"5
			opts.JsonSerializerOptions.Converters.Add(new sevencat.common.json.JsonConverterUtil.DateTimeConverter());
			opts.JsonSerializerOptions.Converters.Add(
				new sevencat.common.json.JsonConverterUtil.DateTimeNullConverter());
		});

		services.AddHttpContextAccessor();

		services.AddOpenApi();

		// 跨域处理：默认允许任意来源（可按需改成指定域名）
		services.AddCors(options =>
		{
			options.AddPolicy("AllowAll", policy =>
			{
				policy.AllowAnyOrigin()
					.AllowAnyMethod()
					.AllowAnyHeader();
			});
		});

		// 调度：Quartz + QuartzBox（内嵌管理面板，默认挂在 /quartz）。
		// 执行历史与 QRTZ_* 表都落在 FreeSql 那个库里：
		// - 历史存储用 QuartzBox.Freesql 的 FreeSqlJobExecutionStore（CodeFirst 自动建 quartz_box_execution 表）
		// - 只有真能用 AdoJobStore 时才建 QRTZ_* 表，否则保持内存 JobStore、不碰库
		// IFreeSql 是 SharpBoot 的 [Bean]，注册期拿不到实例，所以用「延迟初始化」重载：
		// 取实例和建表都推到宿主启动阶段，由 QuartzBox 注册的 IHostedService 在调度器启动前完成。
		var quartzAdo = ResolveQuartzAdo(config);
		services.AddQuartzBoxFreeSql(
			ensureQuartzSchema: quartzAdo is not null,
			configure: options =>
			{
				options.Title = "RuoYi 调度面板";
				// JobStore 落库：任务、触发器、日历都进业务库的 QRTZ_* 表，重启与多实例共享
				options.ConfigureQuartz = quartz => UsePersistentJobStore(quartz, quartzAdo);
			});

		// 操作日志写库后台线程：请求线程只把日志入队，落库在后台完成
		services.AddHostedService<OperLogWorker>();
	}

	/// <summary>
	/// 本项目的 <see cref="DataType"/> 与 Quartz 内置 ADO 驱动的对应关系。
	/// </summary>
	/// <remarks>
	/// Provider 名取自 Quartz 自带的 <c>Quartz.Impl.AdoJobStore.Common.dbproviders.properties</c>；
	/// <see cref="QuartzAdoProvider.Assembly"/> 用来判断驱动包在不在（Quartz 找不到程序集是启动期直接抛异常，
	/// 这里先探一下，好退回内存 JobStore 让应用照常起来）。要接别的库往这张表里加一行即可。
	/// </remarks>
	private static readonly Dictionary<DataType, QuartzAdoProvider> QuartzAdoProviders = new()
	{
		// Quartz 里 "MySql" 那个条目指向 Oracle 的 MySql.Data，本项目用的是 MySqlConnector
		[DataType.MySql] = new("MySqlConnector", "MySqlConnector"),
		[DataType.Sqlite] = new("SQLite", "System.Data.SQLite"),
		[DataType.PostgreSQL] = new("Npgsql", "Npgsql"),
		[DataType.SqlServer] = new("SqlServer", "System.Data.SqlClient"),
		[DataType.Oracle] = new("OracleODPManaged", "Oracle.ManagedDataAccess"),
	};

	private readonly record struct QuartzAdoProvider(string Provider, string Assembly);

	/// <summary>
	/// 让 Quartz 用 AdoJobStore（<c>QRTZ_*</c> 表与 FreeSql 落在同一个库）而不是内存 JobStore。
	/// </summary>
	/// <param name="quartz">Quartz 配置器。</param>
	/// <param name="ado">已解析的 ADO 驱动与连接串；<see langword="null"/> 表示退回内存 JobStore。</param>
	private static void UsePersistentJobStore(
		IServiceCollectionQuartzConfigurator quartz,
		(string Provider, string ConnectionString)? ado)
	{
		if (ado is null)
		{
			return;
		}

		quartz.UsePersistentStore(store =>
		{
			// JobDataMap 按字符串存（Quartz 的 string-data 模式）：升级 Quartz 版本时不用管二进制兼容
			store.UseProperties = true;
			// 用 QuartzBox 内置的 System.Text.Json 序列化器，不额外引 Quartz.Serialization.Json
			store.UseSystemTextJsonSerializer();
			store.UseGenericDatabase(ado.Value.Provider, options => options.ConnectionString = ado.Value.ConnectionString);
		});
	}

	/// <summary>
	/// 按 <c>db:type</c> 解析出 Quartz 要用的 ADO 驱动与连接串；返回 null 表示只能用内存 JobStore。
	/// </summary>
	/// <param name="config">宿主配置。</param>
	private static (string Provider, string ConnectionString)? ResolveQuartzAdo(IConfiguration config)
	{
		var dbType = config.GetValue<string>("db:type");
		if (!Enum.TryParse<DataType>(dbType, ignoreCase: true, out var dataType)
			|| !QuartzAdoProviders.TryGetValue(dataType, out var provider))
		{
			Log.Warn("db:type={0} 没有对应的 Quartz ADO 驱动，Quartz 用内存 JobStore，任务重启后不会保留", dbType);
			return null;
		}

		if (LoadAssembly(provider.Assembly) is null)
		{
			Log.Warn("未引用 {0}，Quartz 用内存 JobStore，任务重启后不会保留", provider.Assembly);
			return null;
		}

		var connectionString = BuildQuartzConnectionString(dataType, config);
		if (string.IsNullOrWhiteSpace(connectionString))
		{
			Log.Warn("db:type={0} 没有连接串配置，Quartz 用内存 JobStore，任务重启后不会保留", dbType);
			return null;
		}

		return (provider.Provider, connectionString);
	}

	/// <summary>Quartz 的连接串：和 FreeSql 指向同一个库（SQLite 的配置项是文件路径，在这里拼成连接串）。</summary>
	/// <param name="dataType">FreeSql 的库类型。</param>
	/// <param name="config">宿主配置。</param>
	private static string BuildQuartzConnectionString(DataType dataType, IConfiguration config)
	{
		if (dataType != DataType.Sqlite)
		{
			// mysql / postgresql / sqlserver / oracle 都用 db:url 这条连接串
			return config.GetValue<string>("db:url");
		}

		var dbfn = config.GetValue<string>("db:fullfn");
		if (string.IsNullOrWhiteSpace(dbfn))
		{
			// 与 DbSqliteConfig 保持一致：没配全名就用可执行目录下的 <shortfn>.db
			dbfn = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, config.GetValue<string>("db:shortfn") + ".db");
		}

		return new System.Data.SQLite.SQLiteConnectionStringBuilder { DataSource = dbfn, Pooling = true }.ToString();
	}

	/// <summary>驱动程序集能不能加载（加载不了就说明没引用这个包）。</summary>
	/// <param name="assemblyName">程序集简单名。</param>
	private static System.Reflection.Assembly LoadAssembly(string assemblyName)
	{
		try
		{
			return System.Reflection.Assembly.Load(assemblyName);
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static void SetupPipeline(WebApplication app)
	{
		app.UseMiddleware<GlobalExceptionMiddleware>();

		// 跨域必须放在静态文件之前：前端可能跨端口直接取 /upload 下的文件（如 axios 取 blob 下载），
		// 静态文件中间件命中后会短路管道，放在它后面的话这些响应就没有 Access-Control-Allow-Origin。
		app.UseCors("AllowAll");

		// 本地文件存储：把 oss:root 挂到 /upload，上传后返回的 url 由这里直接提供访问
		var ossConfig = app.Services.GetRequiredService<MyOssConfig>();
		var ossRoot = ossConfig.EffectiveRoot;
		Directory.CreateDirectory(ossRoot);
		Log.Info("文件存储目录为:{0}，访问前缀为:{1}", ossRoot, ossConfig.EffectiveUrl);
		app.UseStaticFiles(new StaticFileOptions
		{
			FileProvider = new PhysicalFileProvider(ossRoot),
			RequestPath = MyOssConfig.RequestPath,
			OnPrepareResponse = ctx =>
			{
				// 对象名带 uuid，内容不会变，可以长缓存
				ctx.Context.Response.Headers.CacheControl = "public,max-age=31536000";
			},
		});

		// 静态文件前置（放在 UseRouting 之前）：命中即短路管道，未命中则继续往下走路由。
		var exeDir = AppDomain.CurrentDomain.BaseDirectory;
		var wwwdir = Path.Combine(exeDir, "www");
		Directory.CreateDirectory(wwwdir);
		Log.Info("静态文件路径为:{0}", wwwdir);
		var wwwProvider = new PhysicalFileProvider(wwwdir);
		var wwwOptions = new StaticFileOptions
		{
			FileProvider = wwwProvider,
			RequestPath = "",
			OnPrepareResponse = ctx =>
			{
				// index.html 不能缓存，否则前端发版后仍会去取旧资源；其余资源给中等缓存期
				ctx.Context.Response.Headers.CacheControl =
					ctx.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
						? "no-cache"
						: "public,max-age=604800";
			},
		};

		// 静态文件只对「非 /api 开头」的请求生效：/api/** 直接跳过文件探测，交给后面的路由。
		// 注意用 UseWhen（旁路分支，未短路时会汇合回主管道），不要用 MapWhen（终端分支，不会汇合，
		// 会让 /hf、/swagger 以及 SPA 回退这些非 /api 路径在未命中物理文件时直接 404）。
		// StartsWithSegments 是按路径段、忽略大小写匹配，不会把 /apixxx 误判成 /api。
		app.UseWhen(
			ctx => !ctx.Request.Path.StartsWithSegments("/api"),
			branch =>
			{
				// / 内部重写为 /index.html，省掉原来的 302 跳转
				branch.UseDefaultFiles(new DefaultFilesOptions { FileProvider = wwwProvider });
				branch.UseStaticFiles(wwwOptions);
			});

		app.UseRouting();

		app.MapControllers();

		// QuartzBox 管理面板：页面在 /quartz/，API 在 /quartz/api/*。
		// 默认只允许本机（回环地址）访问；要放开远端需要在 AddQuartzBox 里配 DashboardToken 或 AuthorizationPolicy。
		app.MapQuartzBox();
		Log.Info("quartzbox 面板后缀为/quartz");
		app.MapOpenApi();
		app.MapScalarApiReference();
		// // 未知的 /api/** 保持 JSON 404，避免被下面的 SPA 回退吞成 200 HTML
		// app.MapMethods("/api/{**rest}", ["GET", "POST", "PUT", "DELETE", "PATCH"],
		// 	() => Results.Json(new { code = 404, msg = "Not Found" }, statusCode: StatusCodes.Status404NotFound));
		//
		// // SPA 回退：不存在的“非文件”路径（例如刷新 /system/user）返回首页；
		// // 带扩展名的路径（缺失的静态资源）仍返回 404，不会被吞成 HTML
		// app.MapFallbackToFile("{*path:nonfile}", "index.html", wwwOptions);
	}
}
