using System.Runtime.InteropServices;
using CandidateAI.Web.Models;

namespace CandidateAI.Web.Services;

/// <summary>
/// Reads emails directly from the locally installed Outlook desktop app via COM automation.
/// Requires: Windows OS + Microsoft Outlook installed. No Azure app registration or passwords needed.
/// </summary>
public class OutlookComService
{
    private readonly AIService _aiService;

    public OutlookComService(AIService aiService)
    {
        _aiService = aiService;
    }

    /// <summary>
    /// Returns true only when running on Windows with Outlook registered as a COM server.
    /// </summary>
    public static bool IsOutlookAvailable()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return false;
        try
        {
            return Type.GetTypeFromProgID("Outlook.Application") != null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Scans the default Outlook Inbox for emails whose subject contains <paramref name="subjectFilter"/>,
    /// extracts PDF/DOCX attachments (falls back to email body), scores each resume, and returns results.
    /// </summary>
    public async Task<List<EmailJobResult>> ScanInboxAsync(
        string subjectFilter,
        string jobDescription,
        Action<string>? onProgress = null)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException(
                "Outlook COM automation requires Windows with Microsoft Outlook desktop installed.");

        var results = new List<EmailJobResult>();

        dynamic? outlookApp = null;
        dynamic? ns = null;

        try
        {
            var comType = Type.GetTypeFromProgID("Outlook.Application")
                ?? throw new InvalidOperationException(
                    "Microsoft Outlook is not installed or is not registered as a COM server on this machine.");

            outlookApp = Activator.CreateInstance(comType)!;
            ns = outlookApp.GetNamespace("MAPI");

            // Logon with no dialog — uses the default MAPI profile already configured by Outlook.
            // Outlook must be installed and a profile must exist; it does NOT need to be running.
            ns.Logon(System.Reflection.Missing.Value, System.Reflection.Missing.Value, false, false);

            // 6 = olFolderInbox
            dynamic inbox = ns.GetDefaultFolder(6);
            dynamic allItems = inbox.Items;

            // JET query syntax: filter by subject on the server side to avoid iterating everything
            string safeKeyword = subjectFilter.Replace("'", "''");
            dynamic filtered = allItems.Restrict($"[Subject] Like '%{safeKeyword}%'");

            int total = filtered.Count;
            onProgress?.Invoke($"Found {total} email(s) matching \"{subjectFilter}\" in your Outlook Inbox.");

            for (int i = 1; i <= total; i++)
            {
                dynamic? mailItem = null;
                try
                {
                    mailItem = filtered[i];

                    // Class 43 = olMailItem; skip meeting requests, tasks, etc.
                    if (mailItem.Class != 43) continue;

                    string senderName = TryCast<string>(mailItem, "SenderName") ?? "Unknown";
                    string senderEmail = TryCast<string>(mailItem, "SenderEmailAddress") ?? "";
                    string subject = TryCast<string>(mailItem, "Subject") ?? "(no subject)";

                    onProgress?.Invoke($"[{i}/{total}] Processing: {subject} — from {senderName}");

                    string? resumeText = null;
                    string? fileName = null;

                    // --- Try PDF / DOCX attachments first ---
                    dynamic attachments = mailItem.Attachments;
                    int attCount = attachments.Count;

                    for (int j = 1; j <= attCount; j++)
                    {
                        dynamic att = attachments[j];
                        string attName = TryCast<string>(att, "FileName") 
                                      ?? TryCast<string>(att, "DisplayName") 
                                      ?? "";

                        bool isPdf  = attName.EndsWith(".pdf",  StringComparison.OrdinalIgnoreCase);
                        bool isDocx = attName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase)
                                   || attName.EndsWith(".doc",  StringComparison.OrdinalIgnoreCase);

                        if (!isPdf && !isDocx) continue;

                        string tempFile = Path.Combine(
                            Path.GetTempPath(), $"cai_{Guid.NewGuid()}_{attName}");
                        try
                        {
                            att.SaveAsFile(tempFile);
                            using var stream = File.OpenRead(tempFile);
                            resumeText = isPdf
                                ? _aiService.ExtractTextFromPdf(stream)
                                : _aiService.ExtractTextFromWord(stream);
                            fileName = attName;
                        }
                        finally
                        {
                            if (File.Exists(tempFile)) File.Delete(tempFile);
                        }

                        if (!string.IsNullOrWhiteSpace(resumeText)) break;
                    }

                    // --- Fallback: use the plain-text email body ---
                    if (string.IsNullOrWhiteSpace(resumeText))
                    {
                        resumeText = TryCast<string>(mailItem, "Body") ?? "";
                        fileName = "(email body)";
                    }

                    if (string.IsNullOrWhiteSpace(resumeText)) continue;

                    // --- Score via AI ---
                    string rawJson = await _aiService.ScoreResumeAsync(jobDescription, resumeText);
                    string cleanJson = rawJson
                        .Replace("```json", "")
                        .Replace("```", "")
                        .Trim();

                    try
                    {
                        var scoring = System.Text.Json.JsonSerializer.Deserialize<ScoreResult>(
                            cleanJson,
                            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                        if (scoring != null)
                        {
                            results.Add(new EmailJobResult
                            {
                                CandidateName    = senderName,
                                CandidateEmail   = senderEmail,
                                FileName         = fileName,
                                Score            = scoring.Score,
                                Summary          = scoring.Summary,
                                Pros             = scoring.Pros ?? new(),
                                Cons             = scoring.Cons ?? new(),
                                ResumeText       = resumeText.Length > 5000
                                                       ? resumeText[..5000] + "…"
                                                       : resumeText,
                                JobDescription   = jobDescription,
                                EmailSubjectFilter = subjectFilter
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(
                            $"[OutlookCOM] Score parse error for {senderEmail}: {ex.Message}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[OutlookCOM] Error processing item {i}: {ex.Message}");
                }
                finally
                {
                    if (mailItem != null)
                        try { Marshal.ReleaseComObject(mailItem); } catch { }
                }
            }
        }
        finally
        {
            if (ns != null)
                try { ns.Logoff(); Marshal.ReleaseComObject(ns); } catch { }
            if (outlookApp != null)
                try { Marshal.ReleaseComObject(outlookApp); } catch { }
        }

        return results;
    }

    /// <summary>Safe property read from a dynamic COM object — returns null instead of throwing.</summary>
    private static T? TryCast<T>(dynamic obj, string property) where T : class
    {
        try { return (T?)obj.GetType().InvokeMember(property,
            System.Reflection.BindingFlags.GetProperty, null, obj, null); }
        catch { return null; }
    }

    private sealed class ScoreResult
    {
        public int Score { get; set; }
        public string? Summary { get; set; }
        public List<string>? Pros { get; set; }
        public List<string>? Cons { get; set; }
    }
}
