using System;
using System.Collections.Generic;

namespace CandidateAI.Web.Models;

public class EmailJobResult
{
    public int Id { get; set; }
    public string? CandidateEmail { get; set; }
    public string? CandidateName { get; set; }
    public string? FileName { get; set; }
    public int Score { get; set; } // Out of 10
    public string? Summary { get; set; }
    public List<string>? Pros { get; set; } = new List<string>();
    public List<string>? Cons { get; set; } = new List<string>();
    public string? ResumeText { get; set; }
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    
    // Job context
    public string? JobDescription { get; set; }
    public string? EmailSubjectFilter { get; set; }
}
