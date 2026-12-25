using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RbrSetup.Core.Agent
{
    /// <summary>One message in a chat with the model.</summary>
    public sealed class ChatMessage
    {
        public ChatMessage(string role, string content)
        {
            Role = role;
            Content = content ?? "";
        }

        /// <summary>"system", "user" or "assistant".</summary>
        public string Role { get; }
        public string Content { get; }

        // Not named System/User: a member called System would hide the System namespace in callers' code.
        public static ChatMessage FromSystem(string content) => new ChatMessage("system", content);
        public static ChatMessage FromUser(string content) => new ChatMessage("user", content);
        public static ChatMessage FromAssistant(string content) => new ChatMessage("assistant", content);
    }

    /// <summary>Thrown when Ollama can't be reached or answers with an error; the message is shown to the user.</summary>
    public sealed class OllamaException : Exception
    {
        public OllamaException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Talks to a local Ollama server (https://ollama.com), by default at http://localhost:11434.
    /// Uses GET /api/tags to list installed models and POST /api/chat (non-streaming, JSON output).
    /// </summary>
    public sealed class OllamaClient : IDisposable
    {
        public const string DefaultEndpoint = "http://localhost:11434";

        private readonly HttpClient _http;

        /// <param name="handler">Optional; tests pass a fake handler.</param>
        /// <param name="timeout">Local models can take a while on a CPU; the default is 5 minutes.</param>
        public OllamaClient(HttpMessageHandler handler = null, TimeSpan? timeout = null)
        {
            _http = handler != null ? new HttpClient(handler) : new HttpClient();
            _http.Timeout = timeout ?? TimeSpan.FromMinutes(5);
        }

        public void Dispose() => _http.Dispose();

        /// <summary>Names of the installed models, e.g. "llama3.1:8b". Also serves as a connection test.</summary>
        public async Task<IReadOnlyList<string>> ListModelsAsync(string endpoint, CancellationToken cancellation = default)
        {
            string body = await SendAsync(HttpMethod.Get, Url(endpoint, "/api/tags"), null, cancellation).ConfigureAwait(false);

            var root = ParseObject(body);
            if (!(Get(root, "models") is List<object> models)) return Array.Empty<string>();

            return models.OfType<Dictionary<string, object>>()
                         .Select(m => Get(m, "name") as string ?? Get(m, "model") as string)
                         .Where(n => !string.IsNullOrEmpty(n))
                         .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                         .ToList();
        }

        /// <summary>
        /// Sends the conversation and returns the model's reply text. With <paramref name="jsonOutput"/>,
        /// Ollama constrains the reply to valid JSON.
        /// </summary>
        public async Task<string> ChatAsync(string endpoint, string model, IEnumerable<ChatMessage> messages,
                                            bool jsonOutput = true, double temperature = 0.2,
                                            CancellationToken cancellation = default)
        {
            if (string.IsNullOrWhiteSpace(model)) throw new OllamaException("No model is selected. Choose one in File → AI settings.");

            var request = new Dictionary<string, object>
            {
                ["model"] = model,
                ["messages"] = messages.Select(m => (object)new Dictionary<string, object>
                {
                    ["role"] = m.Role,
                    ["content"] = m.Content
                }).ToList(),
                ["stream"] = false,
                ["options"] = new Dictionary<string, object> { ["temperature"] = temperature }
            };
            if (jsonOutput) request["format"] = "json";

            string body = await SendAsync(HttpMethod.Post, Url(endpoint, "/api/chat"), MiniJson.Write(request), cancellation)
                .ConfigureAwait(false);

            var root = ParseObject(body);
            if (Get(root, "message") is Dictionary<string, object> message && Get(message, "content") is string content)
                return content;

            throw new OllamaException("Ollama's answer had no message in it.");
        }

        // ------------------------------------------------------------------ helpers

        private async Task<string> SendAsync(HttpMethod method, Uri url, string json, CancellationToken cancellation)
        {
            using (var request = new HttpRequestMessage(method, url))
            {
                if (json != null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                HttpResponseMessage response;
                try
                {
                    response = await _http.SendAsync(request, cancellation).ConfigureAwait(false);
                }
                catch (TaskCanceledException e) when (!cancellation.IsCancellationRequested)
                {
                    throw new OllamaException("Ollama didn't answer in time. A smaller model, or a GPU, answers faster.", e);
                }
                catch (HttpRequestException e)
                {
                    throw new OllamaException($"Can't reach Ollama at {url.GetLeftPart(UriPartial.Authority)}. " +
                                              "Is it installed and running (ollama serve)?", e);
                }

                using (response)
                {
                    string body = response.Content != null ? await response.Content.ReadAsStringAsync().ConfigureAwait(false) : "";
                    if (response.IsSuccessStatusCode) return body;

                    // Ollama reports errors as {"error": "..."}, e.g. "model 'x' not found".
                    string detail = TryGetError(body) ?? response.ReasonPhrase;
                    throw new OllamaException($"Ollama answered {(int)response.StatusCode}: {detail}");
                }
            }
        }

        private static Uri Url(string endpoint, string path)
        {
            string baseUrl = string.IsNullOrWhiteSpace(endpoint) ? DefaultEndpoint : endpoint.Trim().TrimEnd('/');
            if (!baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                baseUrl = "http://" + baseUrl;

            if (!Uri.TryCreate(baseUrl + path, UriKind.Absolute, out var uri))
                throw new OllamaException($"\"{endpoint}\" is not a valid address. Use something like {DefaultEndpoint}.");
            return uri;
        }

        private static Dictionary<string, object> ParseObject(string body)
        {
            try
            {
                if (MiniJson.Parse(body) is Dictionary<string, object> root) return root;
            }
            catch (FormatException e)
            {
                throw new OllamaException("Ollama's answer was not valid JSON.", e);
            }
            throw new OllamaException("Ollama's answer was not a JSON object.");
        }

        private static string TryGetError(string body)
        {
            try
            {
                return MiniJson.Parse(body) is Dictionary<string, object> root ? Get(root, "error") as string : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private static object Get(Dictionary<string, object> obj, string key) =>
            obj != null && obj.TryGetValue(key, out object value) ? value : null;
    }
}
