using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace CachingProxy;

class Program
{
    private static readonly ConcurrentDictionary<string, CachedResponse> _cache = new();
    private static string? _originUrl;
    private static int _port;

    static async Task Main(string[] args)
    {
        // Parse command line arguments
        if (args.Length == 0)
        {
            ShowUsage();
            return;
        }

        // Handle --clear-cache command
        if (args.Contains("--clear-cache"))
        {
            ClearCache();
            return;
        }

        // Parse --port and --origin arguments
        if (!ParseArguments(args, out _port, out _originUrl))
        {
            ShowUsage();
            return;
        }

        // Validate origin URL
        if (!Uri.TryCreate(_originUrl, UriKind.Absolute, out var originUri))
        {
            Console.WriteLine($"Error: Invalid origin URL: {_originUrl}");
            return;
        }

        Console.WriteLine($"Starting Caching Proxy Server...");
        Console.WriteLine($"Port: {_port}");
        Console.WriteLine($"Origin: {_originUrl}");
        Console.WriteLine("Press Ctrl+C to stop the server\n");

        // Start the HTTP listener
        await StartServer(_port, _originUrl);
    }

    private static bool ParseArguments(string[] args, out int port, out string? originUrl)
    {
        port = 0;
        originUrl = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--port":
                    if (i + 1 < args.Length && int.TryParse(args[i + 1], out port))
                    {
                        i++;
                    }
                    else
                    {
                        Console.WriteLine("Error: --port requires a valid port number");
                        return false;
                    }
                    break;

                case "--origin":
                    if (i + 1 < args.Length)
                    {
                        originUrl = args[i + 1];
                        i++;
                    }
                    else
                    {
                        Console.WriteLine("Error: --origin requires a URL");
                        return false;
                    }
                    break;
            }
        }

        if (port == 0 || string.IsNullOrEmpty(originUrl))
        {
            return false;
        }

        return true;
    }

    private static void ShowUsage()
    {
        Console.WriteLine("Caching Proxy Server");
        Console.WriteLine("\nUsage:");
        Console.WriteLine("  caching-proxy --port <number> --origin <url>");
        Console.WriteLine("  caching-proxy --clear-cache");
        Console.WriteLine("\nExamples:");
        Console.WriteLine("  caching-proxy --port 3000 --origin http://dummyjson.com");
        Console.WriteLine("  caching-proxy --clear-cache");
    }

    private static void ClearCache()
    {
        var count = _cache.Count;
        _cache.Clear();
        Console.WriteLine($"Cache cleared. Removed {count} cached responses.");
    }

    private static async Task StartServer(int port, string originUrl)
    {
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();

        Console.WriteLine($"Server started. Listening on http://localhost:{port}/");

        try
        {
            while (true)
            {
                var context = await listener.GetContextAsync();
                _ = Task.Run(() => HandleRequest(context, originUrl));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Server error: {ex.Message}");
        }
        finally
        {
            listener.Stop();
        }
    }

    private static async Task HandleRequest(HttpListenerContext context, string originUrl)
    {
        var request = context.Request;
        var response = context.Response;

        try
        {
            // Build the cache key from request method and URL path
            var cacheKey = $"{request.HttpMethod}:{request.Url?.PathAndQuery}";
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {request.HttpMethod} {request.Url?.PathAndQuery}");

            // Check if we have a cached response
            if (_cache.TryGetValue(cacheKey, out var cachedResponse))
            {
                // Check if cache is still valid (optional: you can add TTL logic here)
                Console.WriteLine($"  -> Cache HIT");
                
                // Return cached response
                response.StatusCode = cachedResponse.StatusCode;
                response.ContentType = cachedResponse.ContentType;

                // Add X-Cache header
                response.Headers.Add("X-Cache", "HIT");

                // Copy cached headers
                foreach (var header in cachedResponse.Headers)
                {
                    if (header.Key != "Content-Length" && 
                        header.Key != "Transfer-Encoding" &&
                        header.Key != "Connection")
                    {
                        try
                        {
                            response.Headers.Add(header.Key, header.Value);
                        }
                        catch
                        {
                            // Some headers can't be set, skip them
                        }
                    }
                }

                // Write cached body
                await response.OutputStream.WriteAsync(cachedResponse.Body);
                response.Close();
                return;
            }

            // Cache MISS - forward request to origin server
            Console.WriteLine($"  -> Cache MISS - Forwarding to origin");
            
            var originUri = new Uri(originUrl + request.Url?.PathAndQuery);
            var httpClient = new HttpClient();
            
            // Create request to origin server
            var originRequest = new HttpRequestMessage(new HttpMethod(request.HttpMethod), originUri);

            // Copy request headers (excluding some that shouldn't be forwarded)
            var headersToSkip = new HashSet<string> { "Host", "Connection", "Content-Length", "Transfer-Encoding" };
            foreach (string? key in request.Headers.AllKeys)
            {
                if (key != null && !headersToSkip.Contains(key))
                {
                    try
                    {
                        originRequest.Headers.TryAddWithoutValidation(key, request.Headers[key]);
                    }
                    catch
                    {
                        // Skip headers that can't be added
                    }
                }
            }

            // Handle request body for POST/PUT/PATCH requests
            if (request.HasEntityBody && 
                (request.HttpMethod == "POST" || request.HttpMethod == "PUT" || request.HttpMethod == "PATCH"))
            {
                using var reader = new StreamReader(request.InputStream, request.ContentEncoding);
                var body = await reader.ReadToEndAsync();
                originRequest.Content = new StringContent(body, Encoding.UTF8, request.ContentType ?? "application/json");
            }

            // Send request to origin server
            var originResponse = await httpClient.SendAsync(originRequest);

            // Read response body
            var responseBody = await originResponse.Content.ReadAsByteArrayAsync();

            // Cache the response
            var responseHeaders = new Dictionary<string, string>();
            foreach (var header in originResponse.Headers)
            {
                responseHeaders[header.Key] = string.Join(", ", header.Value);
            }
            foreach (var header in originResponse.Content.Headers)
            {
                responseHeaders[header.Key] = string.Join(", ", header.Value);
            }

            var cacheEntry = new CachedResponse
            {
                StatusCode = (int)originResponse.StatusCode,
                ContentType = originResponse.Content.Headers.ContentType?.ToString() ?? "application/json",
                Headers = responseHeaders,
                Body = responseBody,
                CachedAt = DateTime.UtcNow
            };

            _cache.TryAdd(cacheKey, cacheEntry);
            Console.WriteLine($"  -> Response cached");

            // Add X-Cache header
            response.Headers.Add("X-Cache", "MISS");

            // Copy response headers
            foreach (var header in originResponse.Headers)
            {
                try
                {
                    response.Headers.Add(header.Key, string.Join(", ", header.Value));
                }
                catch
                {
                    // Skip headers that can't be set
                }
            }

            foreach (var header in originResponse.Content.Headers)
            {
                if (header.Key != "Content-Length")
                {
                    try
                    {
                        response.Headers.Add(header.Key, string.Join(", ", header.Value));
                    }
                    catch
                    {
                        // Skip headers that can't be set
                    }
                }
            }

            // Set response status and content
            response.StatusCode = (int)originResponse.StatusCode;
            response.ContentType = originResponse.Content.Headers.ContentType?.ToString() ?? "application/json";
            response.ContentLength64 = responseBody.Length;

            // Write response body
            await response.OutputStream.WriteAsync(responseBody);
            response.Close();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  -> Error: {ex.Message}");
            response.StatusCode = 500;
            var errorMessage = Encoding.UTF8.GetBytes($"Internal Server Error: {ex.Message}");
            response.ContentLength64 = errorMessage.Length;
            await response.OutputStream.WriteAsync(errorMessage);
            response.Close();
        }
    }
}

// Class to store cached responses
class CachedResponse
{
    public int StatusCode { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public Dictionary<string, string> Headers { get; set; } = new();
    public byte[] Body { get; set; } = Array.Empty<byte>();
    public DateTime CachedAt { get; set; }
}

