using MongoDB.Driver;
using Src.UrlShortener.Entities;
using Src.UrlShortener.Repositories;

// Mongo ayarları
var mongoClient = new MongoClient("mongodb://localhost:27017");
var database = mongoClient.GetDatabase("UrlShortener");

// Repository’ler
var urlRepo = new BaseRepository<Url>(database);
var urlLogRepo = new BaseRepository<UrlLog>(database);
var logRepo = new BaseRepository<Log>(database);

// Index oluştur (opsiyonel, otomatik)
await urlRepo.EnsureIndexAsync(nameof(Url.ShortCode), unique: true);

var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Handle favicon requests - return a simple 1x1 transparent PNG to avoid browser errors
app.MapGet("/favicon.ico", () => 
{
	// Return a minimal 1x1 transparent PNG (67 bytes)
	var transparentPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChAI9jU8jAAAAAElFTkSuQmCC");
	return Results.Bytes(transparentPng, "image/png");
});

// Handle robots.txt requests
app.MapGet("/robots.txt", (HttpRequest request) =>
{
	return Results.Text("User-agent: *\nDisallow: /", "text/plain");
});

// Handle root URL access - return 404 page
app.MapGet("/", (HttpRequest request) =>
{
	// Log root access attempt
	_ = logRepo.InsertAsync(new Log
	{
		ShortCode = null,
		IpAddress = request.HttpContext.Connection.RemoteIpAddress?.ToString(),
		UserAgent = request.Headers["User-Agent"].ToString(),
		RequestPath = request.Path,
		Message = "Root URL accessed, returned 404"
	});
	
	return Generate404Page();
});

// Catch-all route for any unmatched requests - must be last
app.MapFallback((HttpRequest request) =>
{
	// Log unmatched route access
	_ = logRepo.InsertAsync(new Log
	{
		ShortCode = null,
		IpAddress = request.HttpContext.Connection.RemoteIpAddress?.ToString(),
		UserAgent = request.Headers["User-Agent"].ToString(),
		RequestPath = request.Path,
		Message = $"Unmatched route accessed: {request.Method} {request.Path}{request.QueryString}"
	});
	
	return Generate404Page();
});

app.MapGet("/{shortCode}",
	async (string shortCode, HttpRequest request) =>
	{
		var startTime = DateTimeOffset.UtcNow;
		var stopwatch = System.Diagnostics.Stopwatch.StartNew();
		
		try
		{
			var safeShortCode = shortCode.Length > 50 ? shortCode.Substring(0, 50) : shortCode;

			var url = await urlRepo.GetByFieldAsync(nameof(Url.ShortCode),  safeShortCode);
			if (url == null)
			{
				stopwatch.Stop();
				var endTime = DateTimeOffset.UtcNow;
				
				// Single log for 404 with complete timing info
				_ = logRepo.InsertAsync(new Log
				{
					ShortCode = $"shortCode: {shortCode}, safeShortCode: {safeShortCode}",
					IpAddress = request.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
					UserAgent = request.Headers["User-Agent"].ToString(),
					RequestPath = request.Path,
					Message = $"URL not found (404). Started: {startTime:yyyy-MM-dd HH:mm:ss.fff} UTC, Finished: {endTime:yyyy-MM-dd HH:mm:ss.fff} UTC, Duration: {stopwatch.ElapsedMilliseconds}ms"
				});

				return Generate404Page();
			}

			var userAgentFromHeader = request.Headers["User-Agent"].ToString().ToLower();
			var targetUrl = url.DefaultUrl;

			if (userAgentFromHeader.Contains("android") &&
			    !string.IsNullOrEmpty(url.AndroidUrl))
			{
				targetUrl = url.AndroidUrl;
			}
			else if ((userAgentFromHeader.Contains("iphone") || userAgentFromHeader.Contains("ipad")) &&
			         !string.IsNullOrEmpty(url.IosUrl))
			{
				targetUrl = url.IosUrl;
			}

			stopwatch.Stop();
			var finishTime = DateTimeOffset.UtcNow;

			// Async log for successful redirect
			_ = urlLogRepo.InsertAsync(new UrlLog
			{
				UrlId = url.Id,
				IpAddress = request.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
				UserAgent = userAgentFromHeader,
				ShortCode = $"shortCode: {shortCode}, safeShortCode: {safeShortCode}",
				RedirectedUrl = targetUrl,
				StartTime = startTime,
				FinishTime = finishTime
			});

			return Results.Redirect(targetUrl);
		}
		catch (Exception ex)
		{
			stopwatch.Stop();
			var finishTime = DateTimeOffset.UtcNow;
			
			// Single log for error with complete timing info
			_ = logRepo.InsertAsync(new Log
			{
				ShortCode = shortCode,
				IpAddress = request.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
				UserAgent = request.Headers["User-Agent"].ToString(),
				Message = $"ERROR: {ex.Message} {ex.StackTrace}. Started: {startTime:yyyy-MM-dd HH:mm:ss.fff} UTC, Finished: {finishTime:yyyy-MM-dd HH:mm:ss.fff} UTC, Duration: {stopwatch.ElapsedMilliseconds}ms",
				RequestPath = request.Path,
			});

			// Log to console as well
			Console.WriteLine($"Error occurred in URL shortener: {ex.Message} (Duration: {stopwatch.ElapsedMilliseconds}ms)");

			return GenerateErrorPage();
		}
	});

app.Run();


// Function to generate 404 not found HTML page
static IResult Generate404Page()
{
	var errorHtml = @"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>404 Not Found - URL Shortener</title>
    <style>
        body {
            font-family: Arial, sans-serif;
            background-color: #f5f5f5;
            margin: 0;
            padding: 0;
            display: flex;
            justify-content: center;
            align-items: center;
            min-height: 100vh;
        }
        .error-container {
            background-color: white;
            padding: 40px;
            border-radius: 8px;
            box-shadow: 0 2px 10px rgba(0,0,0,0.1);
            text-align: center;
            max-width: 600px;
        }
        .error-icon {
            font-size: 64px;
            color: #f39c12;
            margin-bottom: 20px;
        }
        h1 {
            color: #333;
            margin-bottom: 15px;
        }
        .language-section {
            margin-bottom: 25px;
            padding-bottom: 20px;
            border-bottom: 1px solid #eee;
        }
        .language-section:last-of-type {
            border-bottom: none;
        }
        .language-title {
            font-weight: bold;
            color: #555;
            margin-bottom: 8px;
        }
        p {
            color: #666;
            line-height: 1.6;
            margin-bottom: 10px;
        }
        .error-code {
            background-color: #f8f9fa;
            padding: 10px;
            border-radius: 4px;
            font-family: monospace;
            color: #666;
            margin-top: 20px;
        }
    </style>
</head>
<body>
    <div class='error-container'>
        <div class='error-icon'>🔍</div>
        
        <div class='language-section'>
            <div class='language-title'>🇺🇸 English</div>
            <h1>Page Not Found</h1>
            <p>The link you're looking for doesn't exist.</p>
        </div>
        
        <div class='language-section'>
            <div class='language-title'>🇩🇪 Deutsch</div>
            <h1>Seite nicht gefunden</h1>
            <p>Der Link, den Sie suchen, existiert nicht.</p>
        </div>
        
        <div class='language-section'>
            <div class='language-title'>🇫🇷 Français</div>
            <h1>Page non trouvée</h1>
            <p>Le lien que vous cherchez n'existe pas.</p>
        </div>
        
        <div class='language-section'>
            <div class='language-title'>🇮🇹 Italiano</div>
            <h1>Pagina non trovata</h1>
            <p>Il link che stai cercando non esiste.</p>
        </div>
        
        <div class='error-code'>Error Code: 404 - Not Found</div>
    </div>
</body>
</html>";
	
	return Results.Content(errorHtml, "text/html", statusCode: 404);
}

// Function to generate error HTML page
static IResult GenerateErrorPage()
{
	var errorHtml = @"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>Error - URL Shortener</title>
    <style>
        body {
            font-family: Arial, sans-serif;
            background-color: #f5f5f5;
            margin: 0;
            padding: 0;
            display: flex;
            justify-content: center;
            align-items: center;
            min-height: 100vh;
        }
        .error-container {
            background-color: white;
            padding: 40px;
            border-radius: 8px;
            box-shadow: 0 2px 10px rgba(0,0,0,0.1);
            text-align: center;
            max-width: 600px;
        }
        .error-icon {
            font-size: 64px;
            color: #e74c3c;
            margin-bottom: 20px;
        }
        h1 {
            color: #333;
            margin-bottom: 15px;
        }
        .language-section {
            margin-bottom: 25px;
            padding-bottom: 20px;
            border-bottom: 1px solid #eee;
        }
        .language-section:last-of-type {
            border-bottom: none;
        }
        .language-title {
            font-weight: bold;
            color: #555;
            margin-bottom: 8px;
        }
        p {
            color: #666;
            line-height: 1.6;
            margin-bottom: 10px;
        }
        .error-code {
            background-color: #f8f9fa;
            padding: 10px;
            border-radius: 4px;
            font-family: monospace;
            color: #666;
            margin-top: 20px;
        }
    </style>
</head>
<body>
    <div class='error-container'>
        <div class='error-icon'>⚠️</div>
        
        <div class='language-section'>
            <div class='language-title'>🇺🇸 English</div>
            <h1>An Error Occurred</h1>
            <p>Something went wrong. Please try again later.</p>
        </div>
        
        <div class='language-section'>
            <div class='language-title'>🇩🇪 Deutsch</div>
            <h1>Ein Fehler ist aufgetreten</h1>
            <p>Etwas ist schief gelaufen. Bitte versuchen Sie es später erneut.</p>
        </div>
        
        <div class='language-section'>
            <div class='language-title'>🇫🇷 Français</div>
            <h1>Une erreur s'est produite</h1>
            <p>Quelque chose s'est mal passé. Veuillez réessayer plus tard.</p>
        </div>
        
        <div class='language-section'>
            <div class='language-title'>🇮🇹 Italiano</div>
            <h1>Si è verificato un errore</h1>
            <p>Qualcosa è andato storto. Riprova più tardi.</p>
        </div>
        
        <div class='error-code'>Error Code: 500 - Internal Server Error</div>
    </div>
</body>
</html>";
	
	return Results.Content(errorHtml, "text/html", statusCode: 500);
}
