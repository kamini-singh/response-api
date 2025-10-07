using System.Text;
using System.Net.Http.Headers;
using System.Text.Json;
namespace ResponseApiPOC
{
    public class SimpleConversation
    {
        // Constants
        private const string ModelName = "o3";
        private const string Endpoint = "https://response-poc-test-resource.services.ai.azure.com/";
        private const string ApiVersion = "preview";
 
        public static async Task Conversation()
        {
            Console.WriteLine("=== Simple Single Question Conversation ===");
 
            // Get user input
            Console.Write("Enter your question: ");
            string userInput = Console.ReadLine();
 
            if (string.IsNullOrWhiteSpace(userInput))
            {
                Console.WriteLine("No question provided. Exiting.");
                return;
            }
 
            using var http = await CreateAuthorizedClientAsync();
            string responsesUrl = $"/openai/v1/responses?api-version={Uri.EscapeDataString(ApiVersion)}";
 
            // Single POST request
            var payload = new
            {
                model = ModelName,
                input = userInput,
                background = true
            };
 
            var responseStr = await PostJsonAsync(http, responsesUrl, payload);
            using var responseJson = JsonDocument.Parse(responseStr);
            string responseId = responseJson.RootElement.GetProperty("id").GetString();
 
            Console.WriteLine($"Response ID: {responseId}");
 
            // Poll for completion and display result
            await PollForCompletionAsync(http, responseId);
 
            Console.WriteLine("Done.");
        }
 
        // Helper method to create authorized HTTP client
        private static async Task<HttpClient> CreateAuthorizedClientAsync()
        {
            var credential = new DefaultAzureCredential();
            var token = await credential.GetTokenAsync(
                new TokenRequestContext(new[] { "https://cognitiveservices.azure.com/.default" }));
            var http = new HttpClient { BaseAddress = new Uri(Endpoint) };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            return http;
        }
 
        // Helper method to post JSON to API
        private static async Task<string> PostJsonAsync(HttpClient http, string url, object payload)
        {
            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await http.PostAsync(url, content);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }
 
        // Helper method to format JSON for pretty printing
        private static string Pretty(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                return JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true });
            }
            catch
            {
                return json; // Return original if parsing fails
            }
        }
 
        // Helper method to poll for completion and print response
        private static async Task PollForCompletionAsync(HttpClient http, string responseId)
        {
            string getUrl = $"/openai/v1/responses/{responseId}?api-version={Uri.EscapeDataString(ApiVersion)}";
            int pollCount = 1;
 
            while (true)
            {
                var resp = await http.GetAsync(getUrl);
                resp.EnsureSuccessStatusCode();
                var content = await resp.Content.ReadAsStringAsync();
 
                using var doc = JsonDocument.Parse(content);
                string status = doc.RootElement.GetProperty("status").GetString();
 
                Console.WriteLine($"Polling {pollCount} (status: {status})...");
                Console.WriteLine(Pretty(content));
 
                if (status == "completed")
                    return;
                if (status == "failed" || status == "cancelled" || status == "incomplete")
                    throw new Exception($"Response ended with status: {status}");
 
                pollCount++;
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }
}