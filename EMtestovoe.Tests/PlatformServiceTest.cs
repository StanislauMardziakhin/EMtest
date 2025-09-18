using EMtestovoe.Services;
using System.Text;
using EMtestovoe.Models;
using Xunit;

namespace EMtestovoe.Tests;

public class PlatformServiceTests
{
    private readonly PlatformService _service = new();
    
    private static readonly string[] ExpectedRuSvrdRevdaPlatforms = ["Яндекс.Директ", "Ревдинский рабочий", "Крутая реклама"];
    
    private static readonly string[] ExpectedRootPlatforms = ["Platform1", "Platform2"];
    
    private static readonly string[] ExpectedLocations = ["/ru", "/ru/svrd"];

    [Fact]
    public async Task LoadAndSearchPlatforms_ReturnsCorrectPlatforms()
    {
        var content = """
            Яндекс.Директ:/ru
            Ревдинский рабочий:/ru/svrd/revda,/ru/svrd/pervik
            Газета уральских москвичей:/ru/msk,/ru/permobl,/ru/chelobl
            Крутая реклама:/ru/svrd
            InvalidLine: : :
            """;
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        
        var loadResult = await _service.LoadPlatformsAsync(stream);
        var platforms = _service.SearchPlatforms("/ru/svrd/revda");
        
        Assert.Equal(4, loadResult.LoadedCount);
        Assert.Equal(1, loadResult.SkippedCount);
        Assert.Equal(3, platforms.Count);
        
        foreach (var expectedName in ExpectedRuSvrdRevdaPlatforms)
        {
            Assert.Contains(platforms, p => p.Name == expectedName);
        }
    }

    [Fact]
    public async Task ConcurrentLoadAndSearch_NoRaceCondition()
    {
        var content = """
            Яндекс.Директ:/ru
            Ревдинский рабочий:/ru/svrd/revda
            """;
        var stream1 = new MemoryStream(Encoding.UTF8.GetBytes(content));
        var stream2 = new MemoryStream(Encoding.UTF8.GetBytes(content));
        
        var loadTask1 = _service.LoadPlatformsAsync(stream1);
        var loadTask2 = _service.LoadPlatformsAsync(stream2);
        var searchTasks = new List<Task<List<SearchResultDto>>>();
        for (var i = 0; i < 100; i++)
        {
            searchTasks.Add(Task.Run(() => _service.SearchPlatforms("/ru/svrd/revda")));
        }

        await Task.WhenAll(loadTask1, loadTask2);
        await Task.WhenAll(searchTasks);
        
        var platforms = _service.SearchPlatforms("/ru/svrd/revda");
        Assert.Contains(platforms, p => p.Name == "Яндекс.Директ");
        Assert.Contains(platforms, p => p.Name == "Ревдинский рабочий");
        
        foreach (var task in searchTasks)
        {
            var result = await task;
            Assert.Contains(result, p => p.Name == "Яндекс.Директ");
            Assert.Contains(result, p => p.Name == "Ревдинский рабочий");
        }
    }

    [Fact]
    public async Task SearchRootLocation_ReturnsAllPlatforms()
    {
        var content = """
            Platform1:/ru
            Platform2:/ru/svrd
            """;
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        await _service.LoadPlatformsAsync(stream);
        
        var platforms = _service.SearchPlatforms("/");
        
        Assert.Equal(2, platforms.Count);
        foreach (var expectedName in ExpectedRootPlatforms)
        {
            Assert.Contains(platforms, p => p.Name == expectedName);
        }
    }

    [Fact]
    public async Task LoadDuplicateLocations_IgnoresDuplicates()
    {
        var content = "Platform1:/ru/svrd,/ru/svrd,/ru/svrd";
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        
        var loadResult = await _service.LoadPlatformsAsync(stream);
        var platforms = _service.SearchPlatforms("/ru/svrd");
        
        Assert.Equal(1, loadResult.LoadedCount);
        Assert.Equal(0, loadResult.SkippedCount);
        Assert.Single(platforms);
        Assert.Equal("Platform1", platforms[0].Name);
    }

    [Fact]
    public async Task LoadLongLocation_Handles255Chars()
    {
        var longLocation = "/" + new string('a', 254);
        var content = $"Platform1:{longLocation}";
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        
        var loadResult = await _service.LoadPlatformsAsync(stream);
        var platforms = _service.SearchPlatforms(longLocation);
        
        Assert.Equal(1, loadResult.LoadedCount);
        Assert.Equal(0, loadResult.SkippedCount);
        Assert.Single(platforms);
        Assert.Equal("Platform1", platforms[0].Name);
    }

    [Fact]
    public async Task LoadEmptyFile_ReturnsZeroLoaded()
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(""));
        
        var loadResult = await _service.LoadPlatformsAsync(stream);
        var platforms = _service.SearchPlatforms("/ru");
        
        Assert.Equal(0, loadResult.LoadedCount);
        Assert.Equal(0, loadResult.SkippedCount);
        Assert.Empty(platforms);
    }

    [Fact]
    public void ParseLine_ValidLine_ReturnsCorrectData()
    {
        var line = "Platform1:/ru,/ru/svrd";
        
        var result = _service.ParseLine(line);
        
        Assert.NotNull(result);
        Assert.Equal("Platform1", result.Value.Name);
        Assert.Equal(ExpectedLocations, result.Value.Locations);
    }

    [Fact]
    public void ParseLine_InvalidLine_ReturnsNull()
    {
        var lines = new[]
        {
            "",
            "InvalidLine: : :",
            "NoLocations:",
            ":NoName",
            "Platform:invalid"
        };

        foreach (var line in lines)
        {
            var result = _service.ParseLine(line);
            
            Assert.Null(result);
        }
    }
}