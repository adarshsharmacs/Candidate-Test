using CandidateAI.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CandidateAI.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TestController : ControllerBase
{
    private readonly OutlookService _outlookService;

    public TestController(OutlookService outlookService)
    {
        _outlookService = outlookService;
    }

    [HttpPost("process-email")]
    public async Task<IActionResult> ProcessEmail(
        [FromBody] EmailTestRequest request)
    {
        try
        {
            Console.WriteLine($"[TEST API] Request received");
            Console.WriteLine($"[TEST API] Email: {request.EmailAddress}");
            Console.WriteLine($"[TEST API] Provider: {request.EmailProvider}");
            Console.WriteLine($"[TEST API] Subject: {request.SubjectFilter}");

            var results = await _outlookService.ProcessEmailsBySubjectAsync(
                request.EmailAddress,
                request.Password,
                request.SubjectFilter,
                request.JobDescription,
                request.EmailProvider ?? "outlook");

            Console.WriteLine($"[TEST API] Success! Got {results.Count} results");
            return Ok(new { success = true, count = results.Count, results });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[TEST API] Error: {ex.Message}");
            Console.WriteLine($"[TEST API] Stack: {ex.StackTrace}");
            return BadRequest(new { success = false, error = ex.Message, stack = ex.StackTrace });
        }
    }
}

public class EmailTestRequest
{
    public string? EmailAddress { get; set; }
    public string? Password { get; set; }
    public string? SubjectFilter { get; set; }
    public string? JobDescription { get; set; }
    public string? EmailProvider { get; set; }
}
