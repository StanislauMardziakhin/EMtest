using EMtestovoe.Models;
using EMtestovoe.Services;
using Microsoft.AspNetCore.Mvc;

namespace EMtestovoe.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PlatformsController : ControllerBase
{
    private readonly IPlatformService _platformService;

    public PlatformsController(IPlatformService platformService)
    {
        _platformService = platformService;
    }

    [HttpPost("load")]
    public async Task<IActionResult> LoadPlatforms(IFormFile file)
    {
        if (file.Length == 0)
            return BadRequest(new { Error = "File is empty" });

        if (!file.FileName.EndsWith(".txt"))
            return BadRequest(new { Error = "Only .txt files allowed" });

        try
        {
            await using var stream = file.OpenReadStream();
            var result = await _platformService.LoadPlatformsAsync(stream);
            return Ok(new {result.LoadedCount, result.SkippedCount });
        }
        catch (IOException)
        {
            return BadRequest(new { Error = "Invalid file format or corrupted stream" });
        }
    }

    [HttpGet("search")]
    public IActionResult SearchPlatforms([FromQuery] SearchRequestDto request)
    {
        if (string.IsNullOrEmpty(request.Location) || !request.Location.StartsWith("/"))
            return BadRequest(new { Error = "Location is invalid. Must be non-empty and start with '/'" });

        var platforms = _platformService.SearchPlatforms(request.Location);
        return Ok(platforms);
    }
}