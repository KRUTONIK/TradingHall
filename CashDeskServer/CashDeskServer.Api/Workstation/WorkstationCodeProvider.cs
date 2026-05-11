using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;

namespace CashDeskServer.Api.Workstation;

public sealed class WorkstationCodeProvider
{
    private readonly IConfiguration _configuration;

    public WorkstationCodeProvider(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string GetWorkstationCode()
    {
        var configured = _configuration["WORKSTATION_CODE"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        var machineName = Environment.MachineName;
        var mac = NetworkInterface.GetAllNetworkInterfaces()
            .FirstOrDefault(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback)?
            .GetPhysicalAddress()
            .ToString();

        var raw = $"{machineName}|{mac}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        return $"WS-{hash[..12]}";
    }

    public string GetMachineName() => Environment.MachineName;
}
