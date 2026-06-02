using System;
using System.Collections.Generic;

namespace CandidateAI.Web.Models;

public class SavedCandidate
{
    public int Id { get; set; }
    public string? FullName { get; set; }
    public string? JobTitle { get; set; }
    public string? LinkedinUrl { get; set; }
    public string? Summary { get; set; }
    public string? SkillsJson { get; set; } // Stored as JSON string
    public DateTime DateSaved { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Sourced"; // ATS Pipeline tracking
}

public class SavedSearch
{
    public int Id { get; set; }
    public string? SearchName { get; set; }
    public string? MandatorySkillsJson { get; set; }
    public string? OptionalSkillsJson { get; set; }
    public int? MinExperience { get; set; }
    public bool ActiveJobSeeking { get; set; }
    public string? LocationJson { get; set; }
    public DateTime DateSaved { get; set; } = DateTime.UtcNow;
}

public class InboundApplicant
{
    public int Id { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? ResumeText { get; set; }
    public int Score { get; set; }
    public string? Summary { get; set; }
    public string Status { get; set; } = "Applied";
    public DateTime DateReceived { get; set; } = DateTime.UtcNow;
}
