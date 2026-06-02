using Microsoft.Graph;
using Microsoft.Graph.Models;
using Azure.Identity;
using CandidateAI.Web.Models;
using System.Text;
using System.IO;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;

namespace CandidateAI.Web.Services;

public class OutlookService
{
    private readonly string _tenantId;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly AIService _aiService;
    private readonly StorageService _storageService;

    public OutlookService(IConfiguration config, AIService aiService, StorageService storageService)
    {
        _tenantId = config["Azure:TenantId"]!;
        _clientId = config["Azure:ClientId"]!;
        _clientSecret = config["Azure:ClientSecret"]!;
        _aiService = aiService;
        _storageService = storageService;
    }

    private GraphServiceClient GetGraphClient()
    {
        var options = new TokenCredentialOptions
        {
            AuthorityHost = AzureAuthorityHosts.AzurePublicCloud
        };

        var clientSecretCredential = new ClientSecretCredential(
            _tenantId, _clientId, _clientSecret, options);

        return new GraphServiceClient(clientSecretCredential);
    }

    public async Task SyncApplicantsAsync(string userEmail, string jdContext)
    {
        var graphClient = GetGraphClient();

        // Fetch emails from the last 7 days with "Application" in subject
        var messages = await graphClient.Users[userEmail].Messages
            .GetAsync(requestConfiguration =>
            {
                requestConfiguration.QueryParameters.Filter = "startsWith(subject, 'Application') or contains(subject, 'Resume')";
                requestConfiguration.QueryParameters.Top = 10;
                requestConfiguration.QueryParameters.Expand = new[] { "attachments" };
            });

        if (messages?.Value == null) return;

        foreach (var message in messages.Value)
        {
            // Simple check to avoid duplicates (could be improved with message ID tracking)
            var existing = await _storageService.GetInboundApplicantsAsync();
            if (existing.Any(a => a.Email == message.From?.EmailAddress?.Address && a.DateReceived == message.ReceivedDateTime?.DateTime))
                continue;

            string? resumeText = null;
            
            // Look for PDF attachments
            if (message.Attachments != null)
            {
                foreach (var attachment in message.Attachments)
                {
                    if (attachment is FileAttachment fileAttachment && 
                        (fileAttachment.ContentType == "application/pdf" || fileAttachment.Name?.EndsWith(".pdf") == true))
                    {
                        using var stream = new MemoryStream(fileAttachment.ContentBytes!);
                        resumeText = _aiService.ExtractTextFromPdf(stream);
                        break; // Just take the first PDF for now
                    }
                }
            }

            // If no PDF, try to use the message body
            if (string.IsNullOrEmpty(resumeText) && !string.IsNullOrEmpty(message.Body?.Content))
            {
                resumeText = message.Body.Content;
            }

            if (!string.IsNullOrEmpty(resumeText))
            {
                // Score the resume
                string rawJson = await _aiService.ScoreResumeAsync(jdContext, resumeText);
                string cleanJson = rawJson.Replace("```json", "").Replace("```", "").Trim();
                
                try 
                {
                    var scoring = System.Text.Json.JsonSerializer.Deserialize<ResumeScoreResult>(cleanJson, 
                        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (scoring != null)
                    {
                        var applicant = new InboundApplicant
                        {
                            FullName = message.From?.EmailAddress?.Name ?? "Unknown Candidate",
                            Email = message.From?.EmailAddress?.Address,
                            ResumeText = resumeText,
                            Score = scoring.Score,
                            Summary = scoring.Summary,
                            DateReceived = message.ReceivedDateTime?.DateTime ?? DateTime.UtcNow
                        };

                        await _storageService.SaveInboundApplicantAsync(applicant);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error parsing score for {message.From?.EmailAddress?.Address}: {ex.Message}");
                }
            }
        }
    }

    private class ResumeScoreResult
    {
        public int Score { get; set; }
        public string? Summary { get; set; }
        public List<string>? Pros { get; set; }
        public List<string>? Cons { get; set; }
    }

    public async Task<List<EmailJobResult>> ProcessEmailsBySubjectAsync(
        string emailAddress, 
        string password, 
        string subjectFilter, 
        string jobDescription,
        string emailProvider = "outlook")
    {
        var results = new List<EmailJobResult>();
        
        try
        {
            Console.WriteLine($"[EMAIL JOB] Starting email processing for {emailAddress}");
            Console.WriteLine($"[EMAIL JOB] Provider: {emailProvider}");
            Console.WriteLine($"[EMAIL JOB] Subject filter: {subjectFilter}");
            
            // Determine IMAP server and settings
            string imapServer = emailProvider.ToLower() == "gmail" ? "imap.gmail.com" : "imap-mail.outlook.com";
            int imapPort = 993;
            
            using (var client = new ImapClient())
            {
                try
                {
                    // Connect to IMAP server
                    await client.ConnectAsync(imapServer, imapPort, true);
                    Console.WriteLine($"[EMAIL JOB] Connected to {imapServer}");
                }
                catch (Exception ex)
                {
                    var errorMsg = $"Failed to connect to {imapServer}:993. ";
                    if (imapServer.Contains("outlook"))
                        errorMsg += "Verify Outlook IMAP is enabled: https://outlook.office.com → Settings → Mail → Forwarding";
                    else
                        errorMsg += "Verify your internet connection and that Gmail IMAP is enabled.";
                    Console.WriteLine($"[EMAIL JOB ERROR] Connection failed: {ex.Message}");
                    throw new Exception(errorMsg, ex);
                }
                
                try
                {
                    // Authenticate with email and password
                    await client.AuthenticateAsync(emailAddress, password);
                    Console.WriteLine($"[EMAIL JOB] Authenticated as {emailAddress}");
                }
                catch (MailKit.Security.AuthenticationException authEx)
                {
                    var errorMsg = $"Authentication failed for {emailAddress}. ";
                    
                    if (emailProvider.ToLower() == "gmail")
                    {
                        errorMsg += "Gmail requires an App Password (not your regular password): " +
                            "https://myaccount.google.com/apppasswords. " +
                            "You must have 2-Step Verification enabled first.";
                    }
                    else
                    {
                        errorMsg += "For Outlook/365: Use your TCS password and ensure IMAP is enabled in your account settings. " +
                            "Go to: https://outlook.office.com → Settings → Mail → Forwarding";
                    }
                    
                    Console.WriteLine($"[EMAIL JOB ERROR] Auth failed: {authEx.Message}");
                    throw new Exception(errorMsg, authEx);
                }
                
                // Open Inbox
                var inbox = client.Inbox;
                await inbox.OpenAsync(MailKit.FolderAccess.ReadOnly);
                Console.WriteLine($"[EMAIL JOB] Inbox opened, total messages: {inbox.Count}");
                
                // Search for emails matching subject filter
                var searchQuery = MailKit.Search.SearchQuery.SubjectContains(subjectFilter);
                var messageIds = await inbox.SearchAsync(searchQuery);
                Console.WriteLine($"[EMAIL JOB] Found {messageIds.Count} emails matching '{subjectFilter}'");
                
                // Process each email
                foreach (var msgId in messageIds)
                {
                    try
                    {
                        var message = await inbox.GetMessageAsync(msgId);
                        Console.WriteLine($"[EMAIL JOB] Processing: {message.Subject}");
                        
                        string? resumeText = null;
                        string? fileName = null;
                        
                        // Extract attachments (PDF or Word)
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment is MimeKit.MimePart mimePart)
                            {
                                var contentType = mimePart.ContentType;
                                var filename = mimePart.FileName;
                                
                                // Check if it's PDF or Word document
                                if ((contentType.MediaType == "application" && 
                                     (contentType.MediaSubtype == "pdf" || contentType.MediaSubtype == "vnd.openxmlformats-officedocument.wordprocessingml.document")) ||
                                    filename?.EndsWith(".pdf") == true ||
                                    filename?.EndsWith(".docx") == true)
                                {
                                    using (var stream = new MemoryStream())
                                    {
                                        await mimePart.Content.DecodeToAsync(stream);
                                        stream.Position = 0;
                                        
                                        if (filename?.EndsWith(".pdf") == true || contentType.MediaSubtype == "pdf")
                                        {
                                            resumeText = _aiService.ExtractTextFromPdf(stream);
                                        }
                                        else if (filename?.EndsWith(".docx") == true || contentType.MediaSubtype == "vnd.openxmlformats-officedocument.wordprocessingml.document")
                                        {
                                            resumeText = _aiService.ExtractTextFromWord(stream);
                                        }
                                        
                                        fileName = filename;
                                        Console.WriteLine($"[EMAIL JOB] Extracted {filename}: {resumeText?.Length ?? 0} characters");
                                        break; // Use first attachment found
                                    }
                                }
                            }
                        }
                        
                        // If no attachment found, try email body
                        if (string.IsNullOrEmpty(resumeText))
                        {
                            if (message.TextBody != null)
                            {
                                resumeText = message.TextBody;
                            }
                            else if (message.HtmlBody != null)
                            {
                                // Strip HTML tags
                                resumeText = System.Text.RegularExpressions.Regex.Replace(message.HtmlBody, "<[^>]*>", "");
                            }
                        }
                        
                        // Score the resume if we have text
                        if (!string.IsNullOrEmpty(resumeText))
                        {
                            Console.WriteLine($"[EMAIL JOB] Scoring candidate...");
                            
                            string rawJson = await _aiService.ScoreResumeAsync(jobDescription, resumeText);
                            string cleanJson = rawJson.Replace("```json", "").Replace("```", "").Trim();
                            
                            try
                            {
                                var scoring = System.Text.Json.JsonSerializer.Deserialize<ResumeScoreResult>(cleanJson, 
                                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                
                                if (scoring != null)
                                {
                                    var fromAddress = message.From?.FirstOrDefault();
                                    var result = new EmailJobResult
                                    {
                                        CandidateName = fromAddress?.Name ?? "Unknown",
                                        CandidateEmail = fromAddress?.ToString(),
                                        FileName = fileName,
                                        Score = scoring.Score,
                                        Summary = scoring.Summary,
                                        Pros = scoring.Pros ?? new List<string>(),
                                        Cons = scoring.Cons ?? new List<string>(),
                                        ResumeText = resumeText,
                                        JobDescription = jobDescription,
                                        EmailSubjectFilter = subjectFilter,
                                        ProcessedAt = DateTime.UtcNow
                                    };
                                    
                                    results.Add(result);
                                    Console.WriteLine($"[EMAIL JOB] ✓ Scored: {result.CandidateName} - {result.Score}/10");
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"[EMAIL JOB] Error parsing score: {ex.Message}");
                            }
                        }
                        else
                        {
                            Console.WriteLine($"[EMAIL JOB] ✗ No resume text found in email");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[EMAIL JOB] Error processing email: {ex.Message}");
                    }
                }
                
                await client.DisconnectAsync(true);
                Console.WriteLine("[EMAIL JOB] Disconnected from IMAP server");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[EMAIL JOB ERROR] {ex.Message}");
            Console.WriteLine($"[EMAIL JOB STACK] {ex.StackTrace}");
            throw; // Re-throw so UI can catch it
        }
        
        Console.WriteLine($"[EMAIL JOB] Processing complete. Total candidates scored: {results.Count}");
        return results;
    }

    /// <summary>
    /// Process emails using Microsoft Graph API - works when IMAP/POP/SFTP are disabled by company policy
    /// Recommended for enterprise Office 365/Azure AD scenarios
    /// </summary>
    public async Task<List<EmailJobResult>> ProcessEmailsBySubjectViaGraphAsync(
        string userEmail,
        string subjectFilter,
        string jobDescription)
    {
        var results = new List<EmailJobResult>();
        
        try
        {
            Console.WriteLine($"[EMAIL JOB GRAPH] Starting email processing using Microsoft Graph API");
            Console.WriteLine($"[EMAIL JOB GRAPH] User: {userEmail}");
            Console.WriteLine($"[EMAIL JOB GRAPH] Subject filter: {subjectFilter}");
            
            var graphClient = GetGraphClient();
            
            // Build OData filter for emails with matching subject from last 30 days
            var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
            var filterQuery = $"contains(subject, '{subjectFilter.Replace("'", "''")}') and receivedDateTime ge {thirtyDaysAgo:O}";
            
            Console.WriteLine($"[EMAIL JOB GRAPH] Filter: {filterQuery}");
            
            // Get emails matching the filter
            var messages = await graphClient.Users[userEmail].Messages
                .GetAsync(requestConfiguration =>
                {
                    requestConfiguration.QueryParameters.Filter = filterQuery;
                    requestConfiguration.QueryParameters.Top = 50; // Limit to 50 emails
                });

            if (messages?.Value == null || messages.Value.Count == 0)
            {
                Console.WriteLine($"[EMAIL JOB GRAPH] No emails found matching '{subjectFilter}'");
                return results;
            }

            Console.WriteLine($"[EMAIL JOB GRAPH] Found {messages.Value.Count} emails");
            
            // Sort by received date descending
            var sortedMessages = messages.Value.OrderByDescending(m => m.ReceivedDateTime).ToList();
            
            foreach (var message in sortedMessages)
            {
                try
                {
                    Console.WriteLine($"[EMAIL JOB GRAPH] Processing: {message.Subject}");
                    
                    string? resumeText = null;
                    string? fileName = null;
                    
                    // Look for PDF or Word attachments
                    if (message.HasAttachments == true)
                    {
                        var attachments = await graphClient.Users[userEmail].Messages[message.Id]
                            .Attachments
                            .GetAsync();

                        if (attachments?.Value != null)
                        {
                            foreach (var attachment in attachments.Value)
                            {
                                // Check if it's a file attachment (not an item attachment)
                                if (attachment.OdataType == "#microsoft.graph.fileAttachment")
                                {
                                    var fileAttachment = (FileAttachment)attachment;
                                    
                                    // Process PDF files
                                    if (fileAttachment.ContentType?.Contains("pdf") == true || 
                                        fileAttachment.Name?.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) == true)
                                    {
                                        try
                                        {
                                            using var stream = new MemoryStream(fileAttachment.ContentBytes ?? Array.Empty<byte>());
                                            resumeText = _aiService.ExtractTextFromPdf(stream);
                                            fileName = fileAttachment.Name;
                                            Console.WriteLine($"[EMAIL JOB GRAPH] Extracted PDF: {fileName}");
                                            break;
                                        }
                                        catch (Exception ex)
                                        {
                                            Console.WriteLine($"[EMAIL JOB GRAPH] Error extracting PDF: {ex.Message}");
                                        }
                                    }
                                    
                                    // Process Word documents
                                    else if (fileAttachment.ContentType?.Contains("word") == true || 
                                             fileAttachment.ContentType?.Contains("officedocument") == true ||
                                             fileAttachment.Name?.EndsWith(".docx", StringComparison.OrdinalIgnoreCase) == true)
                                    {
                                        try
                                        {
                                            using var stream = new MemoryStream(fileAttachment.ContentBytes ?? Array.Empty<byte>());
                                            resumeText = _aiService.ExtractTextFromWord(stream);
                                            fileName = fileAttachment.Name;
                                            Console.WriteLine($"[EMAIL JOB GRAPH] Extracted Word doc: {fileName}");
                                            break;
                                        }
                                        catch (Exception ex)
                                        {
                                            Console.WriteLine($"[EMAIL JOB GRAPH] Error extracting Word doc: {ex.Message}");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    
                    // If no attachment found, try to extract from email body
                    if (string.IsNullOrEmpty(resumeText) && !string.IsNullOrEmpty(message.BodyPreview))
                    {
                        resumeText = message.Body?.Content ?? message.BodyPreview;
                        fileName = "email_body";
                    }

                    if (!string.IsNullOrEmpty(resumeText))
                    {
                        try
                        {
                            // Score the resume
                            string rawJson = await _aiService.ScoreResumeAsync(jobDescription, resumeText);
                            string cleanJson = rawJson.Replace("```json", "").Replace("```", "").Trim();
                            
                            var scoring = System.Text.Json.JsonSerializer.Deserialize<ResumeScoreResult>(cleanJson, 
                                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                            if (scoring != null)
                            {
                                var result = new EmailJobResult
                                {
                                    CandidateName = message.From?.EmailAddress?.Name ?? "Unknown Candidate",
                                    CandidateEmail = message.From?.EmailAddress?.Address,
                                    FileName = fileName,
                                    Score = scoring.Score,
                                    Summary = scoring.Summary,
                                    Pros = scoring.Pros ?? new List<string>(),
                                    Cons = scoring.Cons ?? new List<string>(),
                                    ResumeText = resumeText,
                                    JobDescription = jobDescription,
                                    EmailSubjectFilter = subjectFilter,
                                    ProcessedAt = DateTime.UtcNow
                                };
                                
                                results.Add(result);
                                Console.WriteLine($"[EMAIL JOB GRAPH] ✓ Scored: {result.CandidateName} - {result.Score}/10");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[EMAIL JOB GRAPH] Error parsing score: {ex.Message}");
                        }
                    }
                    else
                    {
                        Console.WriteLine($"[EMAIL JOB GRAPH] ✗ No resume text found in email");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[EMAIL JOB GRAPH] Error processing email: {ex.Message}");
                }
            }
            
            Console.WriteLine($"[EMAIL JOB GRAPH] Processing complete. Total candidates scored: {results.Count}");
            return results;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[EMAIL JOB GRAPH ERROR] {ex.Message}");
            Console.WriteLine($"[EMAIL JOB GRAPH STACK] {ex.StackTrace}");
            throw;
        }
    }
}

