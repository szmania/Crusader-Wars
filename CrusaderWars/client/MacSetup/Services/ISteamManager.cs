using System.Threading.Tasks;

namespace CrusaderWars.client.MacSetup.Services
{
    public interface ISteamManager
    {
        string? GetSteamPath();
        string? GetAttilaPath();
        string? GetWorkshopModsPath();
        Task<bool> SetLaunchOptions(string gameId, string launchOptions);
    }
}
