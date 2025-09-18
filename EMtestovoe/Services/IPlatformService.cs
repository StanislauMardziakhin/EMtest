using EMtestovoe.Models;

namespace EMtestovoe.Services;

public interface IPlatformService
{
    Task<(int LoadedCount, int SkippedCount)> LoadPlatformsAsync(Stream fileStream);
    List<SearchResultDto> SearchPlatforms(string location);
}