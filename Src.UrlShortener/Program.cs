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
			if (url == null || !url.IsActive)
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
					Message = $"URL not found (404). IsActive: {url?.IsActive} Started: {startTime:yyyy-MM-dd HH:mm:ss.fff} UTC, Finished: {endTime:yyyy-MM-dd HH:mm:ss.fff} UTC, Duration: {stopwatch.ElapsedMilliseconds}ms"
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
			else if (string.IsNullOrEmpty(targetUrl))
			{
				return GenerateDeviceSelectionPage(url.AndroidUrl!, url.IosUrl!);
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

// Function to generate device selection HTML page
static IResult GenerateDeviceSelectionPage(string androidUrl, string iosUrl)
{
	var deviceSelectionHtml = $@"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>Choose Your Device - URL Shortener</title>
    <style>
        body {{
            font-family: Arial, sans-serif;
            background-color: #f5f5f5;
            margin: 0;
            padding: 0;
            display: flex;
            justify-content: center;
            align-items: center;
            min-height: 100vh;
        }}
        .container {{
            background-color: white;
            padding: 40px;
            border-radius: 8px;
            box-shadow: 0 2px 10px rgba(0,0,0,0.1);
            text-align: center;
            max-width: 600px;
        }}
        .main-icon {{
            font-size: 64px;
            color: #f39c12;
            margin-bottom: 20px;
        }}
        h1 {{
            color: #333;
            margin-bottom: 30px;
        }}
        .device-options {{
            display: flex;
            gap: 20px;
            justify-content: center;
            margin-bottom: 30px;
            flex-wrap: wrap;
        }}
        .device-button {{
            display: flex;
            flex-direction: column;
            align-items: center;
            background-color: #f8f9fa;
            border: 2px solid #e9ecef;
            border-radius: 8px;
            padding: 30px 20px;
            text-decoration: none;
            color: #333;
            transition: all 0.3s ease;
            min-width: 140px;
            box-shadow: 0 2px 5px rgba(0,0,0,0.1);
        }}
        .device-button:hover {{
            background-color: #e9ecef;
            border-color: #dee2e6;
            transform: translateY(-2px);
            box-shadow: 0 4px 10px rgba(0,0,0,0.15);
        }}
        .android-button:hover {{
            border-color: #3ddc84;
            background-color: #f0fff4;
        }}
        .ios-button:hover {{
            border-color: #007aff;
            background-color: #f0f8ff;
        }}
        .device-icon {{
            display: flex;
            align-items: center;
            justify-content: center;
            width: 60px;
            height: 60px;
            border-radius: 8px;
            margin: 0 auto 12px auto;
        }}
        .android-icon {{
            background-color: #3ddc84;
        }}
        .ios-icon {{
            background-color: #007aff;
        }}
        .device-name {{
            font-weight: bold;
            color: #555;
            font-size: 18px;
            margin-bottom: 5px;
        }}
        .language-subtitles {{
            margin-bottom: 20px;
            font-size: 14px;
            color: #777;
            display: flex;
            gap: 10px;
            justify-content: center;
            flex-wrap: wrap;
        }}
        @media (max-width: 480px) {{
            .language-subtitles {{
                flex-direction: column;
                gap: 5px;
            }}
            .device-options {{
                flex-direction: column;
                align-items: center;
            }}
            .device-button {{
                width: 100%;
                max-width: 200px;
            }}
        }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='main-icon'>📱</div>
        <h1>Choose Your Device</h1>
        <div class='language-subtitles'>
            <span>🇩🇪 Wählen Sie Ihr Gerät</span>
            <span>🇫🇷 Choisissez votre appareil</span>
            <span>🇮🇹 Scegli il tuo dispositivo</span>
        </div>
        
        <div class='device-options'>
            <a href='{androidUrl}' class='device-button android-button'>
                <div class='device-icon android-icon'>
                    <svg fill=""#FFFFFF"" xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 64 64"" width=""32"" height=""32""><path d=""M 19.925781 4.4589844 C 19.796875 4.4749531 19.670281 4.5169375 19.550781 4.5859375 C 19.072781 4.8619375 18.907594 5.4731719 19.183594 5.9511719 L 21.873047 10.609375 C 18.422305 13.348967 15.974304 17.411516 15.246094 22 L 48.820312 22 C 48.186567 17.305005 45.728211 13.207297 42.199219 10.486328 L 44.816406 5.9511719 C 45.092406 5.4731719 44.927219 4.8619375 44.449219 4.5859375 C 43.971219 4.3099375 43.359984 4.4731719 43.083984 4.9511719 L 40.533203 9.3691406 C 38.11257 7.9228488 35.318554 7.0613328 32.324219 7.0039062 C 29.109568 6.9424535 26.093966 7.8451485 23.509766 9.4433594 L 20.916016 4.9511719 C 20.709016 4.5926719 20.3125 4.4110781 19.925781 4.4589844 z M 24.5 14 C 25.328 14 26 14.672 26 15.5 C 26 16.328 25.328 17 24.5 17 C 23.672 17 23 16.328 23 15.5 C 23 14.672 23.672 14 24.5 14 z M 39.5 14 C 40.328 14 41 14.672 41 15.5 C 41 16.328 40.328 17 39.5 17 C 38.672 17 38 16.328 38 15.5 C 38 14.672 38.672 14 39.5 14 z M 15.039062 24.054688 C 15.027063 24.320688 15 24.583562 15 24.851562 L 15 45.90625 C 15 48.16625 16.791 50 19 50 L 22 50 L 22 56.5 C 22 57.881 23.119 59 24.5 59 C 25.881 59 27 57.881 27 56.5 L 27 50 L 37 50 L 37 56.5 C 37 57.881 38.119 59 39.5 59 C 40.881 59 42 57.881 42 56.5 L 42 50 L 45 50 C 47.209 50 49 48.16625 49 45.90625 L 49 24.947266 L 15.039062 24.054688 z M 9.5 25 C 8.119 25 7 26.119 7 27.5 L 7 35.5 C 7 36.881 8.119 38 9.5 38 C 10.881 38 12 36.881 12 35.5 L 12 27.5 C 12 26.119 10.881 25 9.5 25 z M 54.5 25 C 53.119 25 52 26.119 52 27.5 L 52 35.5 C 52 36.881 53.119 38 54.5 38 C 55.881 38 57 36.881 57 35.5 L 57 27.5 C 57 26.119 55.881 25 54.5 25 z""/></svg>
                </div>
                <div class='device-name'>Android</div>
                
            </a>
            
            <a href='{iosUrl}' class='device-button ios-button'>
                <div class='device-icon ios-icon'>
                    <svg width='32' height='32' viewBox='0 0 24 24' fill='white'>
                        <path d='M18.71 19.5c-.83 1.24-1.71 2.45-3.05 2.47-1.34.03-1.77-.79-3.29-.79-1.53 0-2 .77-3.27.82-1.31.05-2.3-1.32-3.14-2.53C4.25 17 2.94 12.45 4.7 9.39c.87-1.52 2.43-2.48 4.12-2.51 1.28-.02 2.5.87 3.29.87.78 0 2.26-1.07 3.81-.91.65.03 2.47.26 3.64 1.98-.09.06-2.17 1.28-2.15 3.81.03 3.02 2.65 4.03 2.68 4.04-.03.07-.42 1.44-1.38 2.83M13 3.5c.73-.83 1.94-1.46 2.94-1.5.13 1.17-.34 2.35-1.04 3.19-.69.85-1.83 1.51-2.95 1.42-.15-1.15.41-2.35 1.05-3.11z'/>
                    </svg>
                </div>
                <div class='device-name'>iOS</div>
                
            </a>
        </div>
    </div>
</body>
</html>";
	
	return Results.Content(deviceSelectionHtml, "text/html");
}
