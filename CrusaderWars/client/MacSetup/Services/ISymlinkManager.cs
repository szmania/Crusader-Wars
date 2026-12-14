using System.Threading.Tasks;

namespace CrusaderWars.client.MacSetup.Services
{
    public interface ISymlinkManager
    {
        Task<int> CreateModSymlinks(string sourceModPath, string targetDataPath);
        Task<bool> CreateSymlink(string source, string target);
    }
}
