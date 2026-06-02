using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using CandidateAI.Web.Models;
using CandidateAI.Web.Services;
using System.Text.Json;
using System.Text;

namespace CandidateAI.Web.Components.Pages;

public partial class SavedItems : ComponentBase
{
    [Inject] public StorageService Store { get; set; } = default!;
    [Inject] public AIService AI { get; set; } = default!;
    [Inject] public NavigationManager Nav { get; set; } = default!;
    [Inject] public IJSRuntime JS { get; set; } = default!;

    private List<SavedCandidate> savedCandidates = new();
    private List<SavedSearch> savedSearches = new();
    private string activeTab = "candidates";

    // Draft State
    private bool isDraftingModalOpen = false;
    private bool isGeneratingDraft = false;
    private string draftingName = "";
    private string draftContext = "We are hiring for a role matching their skills.";
    private string draftedMessage = "";
    private SavedCandidate? activeDraftCandidate;

    protected override async Task OnInitializedAsync()
    {
        await LoadData();
    }

    private async Task LoadData()
    {
        savedCandidates = await Store.GetSavedCandidatesAsync();
        savedSearches = await Store.GetSavedSearchesAsync();
    }

    private async Task DeleteCandidate(int id)
    {
        await Store.DeleteCandidateAsync(id);
        await LoadData();
    }

    private async Task DeleteSearch(int id)
    {
        await Store.DeleteSearchAsync(id);
        await LoadData();
    }

    private void RunSearch(SavedSearch search)
    {
        Nav.NavigateTo($"/sourcer?id={search.Id}");
    }

    private async Task OnStatusChanged(SavedCandidate candidate, ChangeEventArgs e)
    {
        string newStatus = e.Value?.ToString() ?? "Sourced";
        await UpdateStatus(candidate, newStatus);
    }

    private async Task UpdateStatus(SavedCandidate candidate, string newStatus)
    {
        if (string.IsNullOrEmpty(newStatus)) newStatus = "Sourced";
        candidate.Status = newStatus;
        await Store.UpdateCandidateStatusAsync(candidate.Id, newStatus);
    }
    
    private string GetStatusClass(string status) 
    {
        return status switch {
            "Sourced" => "text-primary border-primary",
            "Contacted" => "text-warning border-warning",
            "Interviewing" => "text-info border-info",
            "Rejected" => "text-danger border-danger",
            _ => "text-secondary border-secondary"
        };
    }

    private void DraftMessage(SavedCandidate c)
    {
        activeDraftCandidate = c;
        draftingName = c.FullName ?? "Candidate";
        isDraftingModalOpen = true;
        _ = GenerateDraftInternal();
    }
    
    private async Task RegenerateDraft()
    {
        await GenerateDraftInternal();
    }
    
    private async Task GenerateDraftInternal()
    {
        if (activeDraftCandidate == null) return;
        
        isGeneratingDraft = true;
        StateHasChanged();
        
        try
        {
            var skills = "Various Skills";
            if (!string.IsNullOrEmpty(activeDraftCandidate.SkillsJson))
            {
                var skillsList = JsonSerializer.Deserialize<List<string>>(activeDraftCandidate.SkillsJson);
                if (skillsList != null) skills = string.Join(", ", skillsList);
            }
            
            draftedMessage = await AI.DraftOutreachEmailAsync(
                activeDraftCandidate.FullName ?? "Candidate",
                activeDraftCandidate.Summary ?? "A strong candidate.",
                skills,
                draftContext
            );
        }
        catch (Exception ex)
        {
            draftedMessage = $"Error generating draft: {ex.Message}";
        }
        finally
        {
            isGeneratingDraft = false;
            StateHasChanged();
        }
    }

    private void CloseDraftModal()
    {
        isDraftingModalOpen = false;
        activeDraftCandidate = null;
    }
    
    private async Task CopyDraftToClipboard()
    {
        await JS.InvokeVoidAsync("navigator.clipboard.writeText", draftedMessage);
    }

    private async Task ExportCandidatesToCsv()
    {
        if (savedCandidates == null || !savedCandidates.Any()) return;

        var sb = new StringBuilder();
        sb.AppendLine("ID,FullName,JobTitle,Status,LinkedIn,DateSaved,Skills");
        foreach (var c in savedCandidates)
        {
            string skills = "";
            if (!string.IsNullOrEmpty(c.SkillsJson))
            {
                var skillsList = JsonSerializer.Deserialize<List<string>>(c.SkillsJson);
                if (skillsList != null) skills = string.Join("; ", skillsList);
            }
            
            var name = EscapeCsv(c.FullName);
            var title = EscapeCsv(c.JobTitle);
            var status = EscapeCsv(c.Status);
            var link = EscapeCsv(c.LinkedinUrl);
            var skillsEscaped = EscapeCsv(skills);
            
            sb.AppendLine($"{c.Id},{name},{title},{status},{link},{c.DateSaved.ToString("yyyy-MM-dd")},{skillsEscaped}");
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var base64 = Convert.ToBase64String(bytes);
        var dateStr = DateTime.Now.ToString("yyyyMMdd");

        var jsCmd = "var a = document.createElement('a'); " +
                 "a.href = 'data:text/csv;base64," + base64 + "'; " +
                 "a.download = 'Candidate_Pipeline_" + dateStr + ".csv'; " +
                 "document.body.appendChild(a); " +
                 "a.click(); " +
                 "document.body.removeChild(a);";
                 
        await JS.InvokeVoidAsync("eval", jsCmd);
    }
    
    private string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(",") || value.Contains("\"") || value.Contains("\n"))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}
