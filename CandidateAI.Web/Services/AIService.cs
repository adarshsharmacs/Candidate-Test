using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using System.Text;
using Microsoft.ML.Tokenizers;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace CandidateAI.Web.Services;

public class AIService
{
    private readonly IConfiguration _config;
    private Kernel? _kernel;

    public AIService(IConfiguration config)
    {
        _config = config;
    }

    private Kernel InitializeKernel()
    {
        if (_kernel != null)
            return _kernel;

        var openAiApiKey = _config["OpenAI:ApiKey"];
        var openAiModelId = _config["OpenAI:ModelId"];

        var deploymentName = _config["AzureOpenAI:DeploymentName"];
        var endpoint = _config["AzureOpenAI:Endpoint"];
        var apiKey = _config["AzureOpenAI:ApiKey"];

        var handler = new HttpClientHandler { CheckCertificateRevocationList = false };
        var httpClient = new HttpClient(handler);

        var builder = Kernel.CreateBuilder();

        // Prefer standard OpenAI when configured so non-Azure deployments can run AI features.
        if (!string.IsNullOrEmpty(openAiApiKey) && !string.IsNullOrEmpty(openAiModelId))
        {
            builder.AddOpenAIChatCompletion(
                modelId: openAiModelId,
                apiKey: openAiApiKey,
                httpClient: httpClient
            );

            _kernel = builder.Build();
            return _kernel;
        }

        // If configuration is missing, create a kernel without chat completion
        // This allows the app to start even if Azure OpenAI isn't configured
        if (string.IsNullOrEmpty(deploymentName) || string.IsNullOrEmpty(endpoint) || string.IsNullOrEmpty(apiKey))
        {
            _kernel = Kernel.CreateBuilder().Build();
            return _kernel;
        }

        // Fallback to Azure OpenAI configuration.
        builder.AddAzureOpenAIChatCompletion(
            deploymentName: deploymentName,
            endpoint: endpoint,
            apiKey: apiKey,
            httpClient: httpClient
        );

        _kernel = builder.Build();
        return _kernel;
    }

   public async Task<string> AnalyzeCandidateAsync(string jd, string profile)
{
    var kernel = InitializeKernel();
    var chatService = kernel.GetRequiredService<IChatCompletionService>();
    
    // Notice the DOUBLE $$ here
    string prompt = $$"""
        You are an expert HR Technical Recruiter. 
        Analyze the candidate against the Job Description.
        
        Job Description: {{jd}}
        Candidate Profile: {{profile}}
        
        Return ONLY a JSON object with this exact structure:
        {
            "fitScore": 8,
            "summary": "Short 2 sentence summary.",
            "pros": ["skill 1", "skill 2"],
            "cons": ["missing skill 1"],
            "verdict": "Hire/Strong Hire/No Hire"
        }
        """;
    
    var result = await chatService.GetChatMessageContentAsync(prompt);
    return result.Content ?? "";
}

public async Task<string> ScoreResumeAsync(string jd, string resumeText)
{
    var kernel = InitializeKernel();
    var chatService = kernel.GetRequiredService<IChatCompletionService>();
    
    string prompt = $$"""
        You are an expert technical recruiter. 
        Evaluate the following resume against the provided Job Description.
        
        Job Description: {{jd}}
        Resume Text: {{resumeText}}
        
        Analyze the fit and return ONLY a JSON object with this exact structure:
        {
            "score": 85,
            "summary": "Detailed summary of candidate fit (3-4 sentences).",
            "pros": ["skill 1", "experience 2"],
            "cons": ["missing skill 1"]
        }
        """;
    
    var result = await chatService.GetChatMessageContentAsync(prompt);
    return result.Content ?? "";
}

public async Task<string> ParseJobDescriptionAsync(string jd)
{
    var kernel = InitializeKernel();
    var chatService = kernel.GetRequiredService<IChatCompletionService>();
    
    string prompt = $$"""
        You are an expert HR sourcer. Read the following Job Description and extract the key requirements into a JSON file.
        
        Job Description: {{jd}}
        
        Return ONLY a JSON object with this exact structure (use an empty list or null if not found):
        {
            "mandatorySkills": ["skill 1", "skill 2"],
            "optionalSkills": ["skill 3"],
            "minYearsExperience": 5
        }
        """;
    
    var result = await chatService.GetChatMessageContentAsync(prompt);
    return result.Content ?? "";
}

public async Task<string> DraftOutreachEmailAsync(string candidateName, string candidateSummary, string skills, string jdContext)
{
    var kernel = InitializeKernel();
    var chatService = kernel.GetRequiredService<IChatCompletionService>();
    
    string prompt = $$"""
        You are an expert Technical Recruiter drafting a cold outreach message to highly sought-after engineering talent.
        Write a concise, highly personalized message targeting the candidate.
        
        Candidate Name: {{candidateName}}
        Candidate Summary: {{candidateSummary}}
        Candidate Skills: {{skills}}
        Why we are hiring (Context/JD): {{jdContext}}
        
        Write an energetic email (subject and body) highlighting exactly why this candidate is a fit based on their summary/skills. 
        Keep it under 150 words. Do not use placeholders like [Your Name]. Sign off as "The Talent Team".
        """;
    
    var result = await chatService.GetChatMessageContentAsync(prompt);
    return result.Content ?? "";
}

public string ExtractTextFromPdf(Stream pdfStream)
{
    StringBuilder text = new StringBuilder();
    try 
    {
        // Make sure we can seek and reset to beginning
        if (!pdfStream.CanSeek)
        {
            return "Error: Stream must be seekable to read PDF.";
        }
        
        pdfStream.Position = 0;

        // Check if stream has data
        if (pdfStream.Length == 0)
        {
            return "Error: PDF file is empty.";
        }

        Console.WriteLine($"PDF Stream Length: {pdfStream.Length} bytes");

        using (PdfReader reader = new PdfReader(pdfStream))
        using (PdfDocument pdfDoc = new PdfDocument(reader))
        {
            int pageCount = pdfDoc.GetNumberOfPages();
            Console.WriteLine($"PDF has {pageCount} pages");

            for (int i = 1; i <= pageCount; i++)
            {
                var strategy = new SimpleTextExtractionStrategy();
                string pageText = PdfTextExtractor.GetTextFromPage(pdfDoc.GetPage(i), strategy);
                text.AppendLine(pageText);
                text.AppendLine(); // Add spacing between pages
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"PDF Extraction Error: {ex.Message}");
        Console.WriteLine($"Stack Trace: {ex.StackTrace}");
        return $"Error extracting PDF: {ex.Message}";
    }
    
    string result = text.ToString().Trim();
    return string.IsNullOrEmpty(result) ? "No text found in PDF." : result;
}

public string ExtractTextFromWord(Stream docxStream)
{
    StringBuilder text = new StringBuilder();
    try
    {
        if (!docxStream.CanSeek)
        {
            return "Error: Stream must be seekable to read Word document.";
        }

        docxStream.Position = 0;

        if (docxStream.Length == 0)
        {
            return "Error: Word document is empty.";
        }

        Console.WriteLine($"Word Stream Length: {docxStream.Length} bytes");

        using (WordprocessingDocument wordDoc = WordprocessingDocument.Open(docxStream, false))
        {
            if (wordDoc.MainDocumentPart?.Document?.Body == null)
            {
                return "Error: Could not read Word document structure.";
            }

            Body body = wordDoc.MainDocumentPart.Document.Body;
            
            foreach (var paragraph in body.Descendants<Paragraph>())
            {
                foreach (var run in paragraph.Descendants<Run>())
                {
                    foreach (var textElement in run.Descendants<Text>())
                    {
                        text.Append(textElement.Text);
                    }
                }
                text.AppendLine();
            }

            // Also extract from tables
            foreach (var table in body.Descendants<Table>())
            {
                foreach (var row in table.Descendants<TableRow>())
                {
                    foreach (var cell in row.Descendants<TableCell>())
                    {
                        foreach (var paragraph in cell.Descendants<Paragraph>())
                        {
                            foreach (var run in paragraph.Descendants<Run>())
                            {
                                foreach (var textElement in run.Descendants<Text>())
                                {
                                    text.Append(textElement.Text);
                                }
                            }
                        }
                        text.Append(" | ");
                    }
                    text.AppendLine();
                }
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Word Extraction Error: {ex.Message}");
        Console.WriteLine($"Stack Trace: {ex.StackTrace}");
        return $"Error extracting Word document: {ex.Message}";
    }

    string result = text.ToString().Trim();
    return string.IsNullOrEmpty(result) ? "No text found in Word document." : result;
}

public int GetTokenCount(string text)
{
    if (string.IsNullOrEmpty(text)) return 0;
    
    // Use the gpt-4o tokenizer (which mini also uses)
    var tokenizer = TiktokenTokenizer.CreateForModel("gpt-4o");
    return tokenizer.CountTokens(text);
}

}