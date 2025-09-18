using System.ComponentModel.DataAnnotations;

namespace EMtestovoe.Models;

public class SearchRequestDto
{
    [Required]
    public string Location { get; set; } = string.Empty;
}
