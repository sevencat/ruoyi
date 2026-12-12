namespace sevencat.ruoyi.ioc;

/// <summary>
/// 把「按实现类型登记的带键服务」改写成「带键工厂」。
/// </summary>
/// <remarks>
/// <para>
/// SharpBoot 的宿主桥接只对带键注册支持工厂形式（<c>KeyedImplementationFactory</c>）：
/// 形如 <c>services.AddKeyedSingleton&lt;TService&gt;(key)</c> 的实现类型注册会被当成
/// 「没有扫描元数据的注册」用反射构造，构造函数里的 <c>[ServiceKey] string documentName</c>
/// 这类由键提供的参数因此解析不到，抛 <c>InjectionException</c>。
/// </para>
/// <para>
/// 典型受害者是 <c>AddOpenApi()</c>：它把 <c>OpenApiDocumentService</c>、
/// <c>OpenApiSchemaService</c> 以文档名（<c>v1</c>）为键按实现类型登记，
/// 于是 <c>/openapi/v1.json</c> 直接 500。这里把这类描述符换成：
/// 用 <see cref="ActivatorUtilities.CreateInstance(IServiceProvider, Type, object[])"/>
/// 构造，并把服务键作为显式参数传入——与 Microsoft DI 自己处理 <c>[ServiceKey]</c> 的方式一致。
/// </para>
/// <para>
/// 只有在 SharpBoot 修好带键实现类型注册后才能删掉这里。
/// </para>
/// </remarks>
public static class KeyedTypeRegistrationBridge
{
	/// <summary>
	/// 就地改写服务集合里所有「带键 + 实现类型」的描述符。
	/// </summary>
	/// <param name="services">宿主服务集合。</param>
	/// <returns>同一个服务集合，便于链式调用。</returns>
	public static IServiceCollection BridgeKeyedImplementationTypes(this IServiceCollection services)
	{
		// 先取快照：循环里会替换描述符，不能边遍历边改
		var targets = services.Where(static d => d.IsKeyedService && d.KeyedImplementationType is not null).ToList();

		foreach (var descriptor in targets)
		{
			var implementationType = descriptor.KeyedImplementationType!;
			var serviceKey = descriptor.ServiceKey;

			// 只有构造函数声明了 [ServiceKey] 参数时才把键当显式参数传：
			// ActivatorUtilities 对「用不上的显式参数」会直接报错。
			var takesKey = implementationType.GetConstructors()
				.Any(static ctor => ctor.GetParameters()
					.Any(static parameter => parameter.IsDefined(typeof(ServiceKeyAttribute), inherit: false)));

			services[services.IndexOf(descriptor)] = new ServiceDescriptor(
				descriptor.ServiceType,
				serviceKey,
				(provider, _) => takesKey
					? ActivatorUtilities.CreateInstance(provider, implementationType, serviceKey!)
					: ActivatorUtilities.CreateInstance(provider, implementationType),
				descriptor.Lifetime);
		}

		return services;
	}
}
