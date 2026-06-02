using Microsoft.EntityFrameworkCore;
using CandidateAI.Web.Data;
using CandidateAI.Web.Models;
using System.Text.Json;

namespace CandidateAI.Web.Services;

public class StorageService
{
    private readonly IDbContextFactory<CandidateContext> _contextFactory;

    public StorageService(IDbContextFactory<CandidateContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task SaveCandidateAsync(PDLProfile profile)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        var saved = new SavedCandidate
        {
            FullName = profile.FullName,
            JobTitle = profile.JobTitle,
            LinkedinUrl = profile.LinkedinUrl,
            Summary = profile.Summary,
            SkillsJson = JsonSerializer.Serialize(profile.Skills)
        };
        context.SavedCandidates.Add(saved);
        await context.SaveChangesAsync();
    }

    public async Task<List<SavedCandidate>> GetSavedCandidatesAsync()
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        return await context.SavedCandidates.OrderByDescending(c => c.DateSaved).ToListAsync();
    }

    public async Task DeleteCandidateAsync(int id)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        var candidate = await context.SavedCandidates.FindAsync(id);
        if (candidate != null)
        {
            context.SavedCandidates.Remove(candidate);
            await context.SaveChangesAsync();
        }
    }

    public async Task UpdateCandidateStatusAsync(int id, string status)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        var candidate = await context.SavedCandidates.FindAsync(id);
        if (candidate != null)
        {
            candidate.Status = status;
            await context.SaveChangesAsync();
        }
    }

    public async Task SaveSearchAsync(string name, List<string> mandatorySkills, List<string> optionalSkills, int? minExperience, bool activeJobSeeking, string? country, string? region, string? locality)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        var location = new { Country = country, Region = region, Locality = locality };
        var saved = new SavedSearch
        {
            SearchName = name,
            MandatorySkillsJson = JsonSerializer.Serialize(mandatorySkills),
            OptionalSkillsJson = JsonSerializer.Serialize(optionalSkills),
            MinExperience = minExperience,
            ActiveJobSeeking = activeJobSeeking,
            LocationJson = JsonSerializer.Serialize(location)
        };
        context.SavedSearches.Add(saved);
        await context.SaveChangesAsync();
    }

    public async Task<List<SavedSearch>> GetSavedSearchesAsync()
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        return await context.SavedSearches.OrderByDescending(s => s.DateSaved).ToListAsync();
    }

    public async Task DeleteSearchAsync(int id)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        var search = await context.SavedSearches.FindAsync(id);
        if (search != null)
        {
            context.SavedSearches.Remove(search);
            await context.SaveChangesAsync();
        }
    }

    // Inbound Applicants
    public async Task SaveInboundApplicantAsync(InboundApplicant applicant)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        context.InboundApplicants.Add(applicant);
        await context.SaveChangesAsync();
    }

    public async Task<List<InboundApplicant>> GetInboundApplicantsAsync()
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        return await context.InboundApplicants.OrderByDescending(a => a.DateReceived).ToListAsync();
    }

    public async Task DeleteInboundApplicantAsync(int id)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        var applicant = await context.InboundApplicants.FindAsync(id);
        if (applicant != null)
        {
            context.InboundApplicants.Remove(applicant);
            await context.SaveChangesAsync();
        }
    }

    public async Task UpdateInboundApplicantStatusAsync(int id, string status)
    {
        using var context = await _contextFactory.CreateDbContextAsync();
        var applicant = await context.InboundApplicants.FindAsync(id);
        if (applicant != null)
        {
            applicant.Status = status;
            await context.SaveChangesAsync();
        }
    }
}
