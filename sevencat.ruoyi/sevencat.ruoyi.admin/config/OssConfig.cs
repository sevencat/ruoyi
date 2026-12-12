using System.Net;
using System.Net.Sockets;
using SharpBoot.Attributes;
using Minio;
using sevencat.common;
using sevencat.ruoyi.common.oss;
using sevencat.ruoyi.config.impl;
using sevencat.ruoyi.config.properties;

namespace sevencat.ruoyi.config;

// 说明：IOssClient 只在下面这一个 [Bean] 工厂里注册，由 oss.osstype 决定返回本地实现还是 MinIO 实现。
//       两个实现类本身都不要加 [Component]/[Service]，否则会出现两个 IOssClient 候选，
//       SysOssService 构造注入时会报 “无法注入：IOssClient 有 2 个候选，且没有 [Primary]”。
//       如需强制走真实 MinIO，改 appsettings.json 的 oss.osstype = 2 即可（或把下面工厂改成直接返回 MinioOssClient）。
[Configuration]
public class OssConfig
{
	[Bean]
	public IOssClient CreateOssClient(MyOssConfig miconfig)
	{
		if (miconfig.OssType == 1)
		{
			return new LocalOssClient(miconfig);
		}
		else
		{
			var minioc = CreateMinio(miconfig);
			return new MinioOssClient(minioc, miconfig);
		}
	}

	private HttpClient CreateMinioHc(MyOssConfig miconfig)
	{
		if (miconfig.RealIp.IsNullOrWhiteSpace())
			return new HttpClient();
		var socketsHandler = new SocketsHttpHandler
		{
			ConnectCallback = async (context, cancellationToken) =>
			{
				var ipAddress = IPAddress.Parse(miconfig.RealIp);
				var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
				await socket.ConnectAsync(new IPEndPoint(ipAddress, context.DnsEndPoint.Port), cancellationToken);
				return new NetworkStream(socket, ownsSocket: true);
			}
		};
		return new HttpClient(socketsHandler);
	}

	public IMinioClient CreateMinio(MyOssConfig miconfig)
	{
		var customHttpClient = CreateMinioHc(miconfig);
		var minio = new MinioClient()
			.WithEndpoint(miconfig.EndPoint)
			.WithCredentials(miconfig.User, miconfig.Pwd)
			.WithSSL(false)
			.WithHttpClient(customHttpClient)
			.Build();
		return minio;
	}
}