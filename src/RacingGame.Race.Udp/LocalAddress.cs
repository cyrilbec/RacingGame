using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RacingGame.Race.Udp;

/// <summary>Adresse à communiquer pour rejoindre cette machine : première IPv4 d'une interface active, non bouclée, avec passerelle ; sinon le nom de la machine.</summary>
public static class LocalAddress
{
    public static string Find()
    {
        try
        {
            foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (network.OperationalStatus != OperationalStatus.Up || network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                IPInterfaceProperties properties = network.GetIPProperties();
                if (!properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any))) continue;
                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(unicast.Address)) return unicast.Address.ToString();
            }
        }
        catch (NetworkInformationException) { }
        return Environment.MachineName;
    }
}
