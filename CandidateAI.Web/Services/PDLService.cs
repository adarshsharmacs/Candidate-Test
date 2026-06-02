using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace CandidateAI.Web.Services;
using CandidateAI.Web.Models;

public class PDLService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public PDLService(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        _apiKey = config["PDL:ApiKey"]!;
    }

    public async Task<List<PDLProfile>> SearchCandidatesAsync(
        List<string> mandatorySkills,
        List<string> optionalSkills,
        int? minYearsExperience,
        bool activelyJobSeeking,
        string location_country, 
        string location_region, 
        string location_locality,
        bool matchAll = false)
{
    var url = "https://api.peopledatalabs.com/v5/person/search";

    // Validate mandatory skills list
    if (mandatorySkills == null || mandatorySkills.Count == 0)
    {
        Console.WriteLine("[PDL ERROR] Mandatory skills list cannot be empty");
        return new List<PDLProfile>();
    }

    object requestBody;
    
    // Clean skills to remove potential trailing punctuation from AI extraction
    var cleanSkills = mandatorySkills
        .Select(s => s.Trim().TrimEnd(')', '.', ',', ';'))
        .Where(s => !string.IsNullOrWhiteSpace(s))
        .ToList();

    if (activelyJobSeeking)
    {
        // Build Elasticsearch query
        var mustConditions = new List<object>();
        
        // Add experience filter
        if (minYearsExperience.HasValue && minYearsExperience.Value > 0)
        {
            mustConditions.Add(new { range = new { inferred_years_experience = new { gte = minYearsExperience.Value } } });
        }
        // Add location filters
        if (!string.IsNullOrWhiteSpace(location_country))
        {
            mustConditions.Add(new { match = new { location_country = location_country.ToLower() } });
        }
        if (!string.IsNullOrWhiteSpace(location_region))
        {
            mustConditions.Add(new { match = new { location_region = location_region.ToLower() } });
        }
        if (!string.IsNullOrWhiteSpace(location_locality))
        {
            mustConditions.Add(new { match = new { location_locality = location_locality.ToLower() } });
        }
        
        // Add "actively looking" filter
        var headlineKeywords = new[] { "open to work", "seeking", "looking for", "actively looking", "available" };
        var headlineShould = headlineKeywords.Select(kw => new { match = new { headline = kw } }).ToList();
        
        mustConditions.Add(new
        {
            @bool = new
            {
                should = headlineShould
            }
        });

        // Skills logic
        var skillsMatches = cleanSkills.Select(s => new { match = new { skills = s.ToLower() } }).ToList();
        
        if (matchAll)
        {
            // If matchAll, every skill must be a must condition
            foreach (var skillMatch in skillsMatches)
            {
                mustConditions.Add(skillMatch);
            }
        }
        else 
        {
            // If Best Match, at least one must match
            mustConditions.Add(new
            {
                @bool = new
                {
                    should = skillsMatches
                }
            });
        }
        
        requestBody = new
        {
            query = new
            {
                @bool = new
                {
                    must = mustConditions
                }
            },
            size = 10,
            pretty = true
        };
        
        Console.WriteLine($"[PDL QUERY] Using Elasticsearch (MatchAll: {matchAll})");
    }
    else
    {
        // Build SQL query
        var escapedMandatorySkills = cleanSkills.Select(s => s.ToLower().Replace("'", "''"));
        
        var skillConditions = escapedMandatorySkills.Select(skill => $"skills LIKE '%{skill}%'");
        string operatorStr = matchAll ? " AND " : " OR ";
        string sqlQuery = $"SELECT * FROM person WHERE ({string.Join(operatorStr, skillConditions)})";
        
        // Add minimum years of experience filter
        if (minYearsExperience.HasValue && minYearsExperience.Value > 0)
        {
            sqlQuery += $" AND inferred_years_experience >= {minYearsExperience.Value}";
        }
        
        // Add location filters
        if (!string.IsNullOrWhiteSpace(location_country))
        {
            sqlQuery += $" AND location_country LIKE '%{location_country.ToLower().Replace("'", "''")}%'";
        }
        
        if (!string.IsNullOrWhiteSpace(location_region))
        {
            sqlQuery += $" AND location_region LIKE '%{location_region.ToLower().Replace("'", "''")}%'";
        }
        
        if (!string.IsNullOrWhiteSpace(location_locality))
        {
            sqlQuery += $" AND location_locality LIKE '%{location_locality.ToLower().Replace("'", "''")}%'";
        }

        requestBody = new
        {
            sql = sqlQuery,
            size = 10,
            pretty = true
        };
        
        Console.WriteLine($"[PDL QUERY] {sqlQuery} (Size: 10)");
    }

    try 
    {
        var jsonBody = JsonSerializer.Serialize(requestBody);
        Console.WriteLine($"[PDL REQUEST BODY] {jsonBody}");

        var request = new HttpRequestMessage(HttpMethod.Get, url)
        {
            Content = new StringContent(
                jsonBody,
                Encoding.UTF8,
                "application/json"
            )
        };

        request.Headers.Add("X-Api-Key", _apiKey);

        var response = await _httpClient.SendAsync(request);
        
        if (!response.IsSuccessStatusCode)
        {
            // 404 means no results found, which is a valid business scenario
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                Console.WriteLine($"[PDL INFO] No records found matching criteria.");
                return new List<PDLProfile>();
            }

            var errorContent = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"[PDL ERROR] {response.StatusCode}: {errorContent}");
            return new List<PDLProfile>();
        }

        var result = await response.Content.ReadFromJsonAsync<PDLResponse>();
        
        Console.WriteLine($"[PDL SUCCESS] Found {result?.Total ?? 0} total matches, returned {result?.Data?.Count ?? 0} profiles");
        
        return result?.Data ?? new List<PDLProfile>();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[CRASH] {ex.Message}");
        Console.WriteLine($"[STACK] {ex.StackTrace}");
        return new List<PDLProfile>();
    }
}
}