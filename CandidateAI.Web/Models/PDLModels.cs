using System.Text.Json.Serialization;

namespace CandidateAI.Web.Models;

public class PDLResponse 
{ 
    [JsonPropertyName("status")]
    public int Status { get; set; }
    
    [JsonPropertyName("data")]
    public List<PDLProfile> Data { get; set; } = new();
    
    [JsonPropertyName("total")]
    public int Total { get; set; }
    
    [JsonPropertyName("scroll_token")]
    public string? ScrollToken { get; set; }
}

public class PDLProfile 
{ 
    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }
    
    [JsonPropertyName("job_title")]
    public string? JobTitle { get; set; }
    
    [JsonPropertyName("linkedin_url")]
    public string? LinkedinUrl { get; set; }

    [JsonPropertyName("summary")]
    public string? Summary { get; set; }

    [JsonPropertyName("skills")]
    public List<string> Skills { get; set; } = new();
}