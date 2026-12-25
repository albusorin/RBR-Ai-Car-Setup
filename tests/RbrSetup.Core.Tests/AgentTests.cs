using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RbrSetup.Core.Agent;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simple;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class MiniJsonTests
    {
        [Fact]
        public void Parses_nested_values()
        {
            var root = (Dictionary<string, object>)MiniJson.Parse(
                "{\"a\": [1, 2.5, -3e2], \"b\": {\"c\": \"x\\ny \\u00e9\"}, \"d\": true, \"e\": null}");

            Assert.Equal(new object[] { 1.0, 2.5, -300.0 }, (List<object>)root["a"]);
            Assert.Equal("x\ny é", ((Dictionary<string, object>)root["b"])["c"]);
            Assert.Equal(true, root["d"]);
            Assert.Null(root["e"]);
        }

        [Fact]
        public void Writes_and_reads_back()
        {
            var value = new Dictionary<string, object>
            {
                ["text"] = "quote \" backslash \\ newline \n",
                ["number"] = 0.1,
                ["list"] = new List<object> { 1, "two", false }
            };

            var back = (Dictionary<string, object>)MiniJson.Parse(MiniJson.Write(value));

            Assert.Equal(value["text"], back["text"]);
            Assert.Equal(0.1, back["number"]);
            Assert.Equal(3, ((List<object>)back["list"]).Count);
        }

        [Theory]
        [InlineData("{\"a\": }")]
        [InlineData("{\"a\": 1")]
        [InlineData("[1, 2] extra")]
        [InlineData("\"unterminated")]
        public void Rejects_bad_json(string json) => Assert.Throws<FormatException>(() => MiniJson.Parse(json));
    }

    public class SetupAgentTests
    {
        private static CarSetup LoadSample() => SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

        [Fact]
        public void System_prompt_lists_every_control_with_its_current_value_and_range()
        {
            string prompt = SetupAgent.BuildSystemPrompt(LoadSample(), "d_gravel.lsp");

            Assert.Contains("d_gravel.lsp", prompt);
            Assert.All(SimpleCatalog.All, c => Assert.Contains(c.Id + " | ", prompt));
            Assert.Contains("front-springs | Front springs | 50 | N/mm | 10 | 250 | 0.5", prompt);
            Assert.Contains("\"changes\"", prompt);
        }

        [Fact]
        public void Messages_put_history_between_the_system_prompt_and_the_new_request()
        {
            var history = new[] { ChatMessage.FromUser("softer"), ChatMessage.FromAssistant("{\"changes\": []}") };

            var messages = SetupAgent.BuildMessages(LoadSample(), "x.lsp", history, "a bit more");

            Assert.Equal(new[] { "system", "user", "assistant", "user" }, messages.Select(m => m.Role));
            Assert.Equal("a bit more", messages[3].Content);
        }

        [Fact]
        public void Parses_a_clean_reply()
        {
            var setup = LoadSample();
            const string reply = "{\"summary\": \"Softer front for grip.\", \"changes\": [" +
                                 "{\"id\": \"rear-springs\", \"value\": 40, \"reason\": \"more rear grip\"}," +
                                 "{\"id\": \"front-springs\", \"value\": 45, \"reason\": \"less understeer\"}]}";

            var proposal = SetupAgent.ParseReply(reply, setup);

            Assert.Equal("Softer front for grip.", proposal.Summary);
            Assert.Equal(new[] { "front-springs", "rear-springs" }, proposal.Changes.Select(c => c.Control.Id)); // catalog order
            Assert.Equal(50, proposal.Changes[0].Current);
            Assert.Equal(45, proposal.Changes[0].Proposed);
            Assert.Equal("less understeer", proposal.Changes[0].Reason);
            Assert.Empty(proposal.Warnings);
            Assert.Equal(50000, setup.FrontLeft.Springs.Stiffness); // parsing never changes the setup
        }

        [Fact]
        public void Tolerates_code_fences_names_and_numbers_as_text()
        {
            const string reply = "Here you go:\n```json\n{\"summary\": \"s\", \"changes\": [" +
                                 "{\"id\": \"Front tyre pressure\", \"value\": \"2,0 bar\"}]}\n```";

            var change = Assert.Single(SetupAgent.ParseReply(reply, LoadSample()).Changes);

            Assert.Equal("front-tyres", change.Control.Id);
            Assert.Equal(2.0, change.Proposed);
        }

        [Fact]
        public void Clamps_snaps_and_reports_problems()
        {
            const string reply = "{\"changes\": [" +
                                 "{\"id\": \"front-springs\", \"value\": 900}," +   // above max
                                 "{\"id\": \"rear-springs\", \"value\": 45}," +     // unchanged
                                 "{\"id\": \"turbo-boost\", \"value\": 2}," +       // unknown
                                 "{\"id\": \"front-arb\"}," +                       // no value
                                 "{\"id\": \"rear-arb\", \"value\": 32.3}]}";        // snapped to the 0.5 step

            var proposal = SetupAgent.ParseReply(reply, LoadSample());

            Assert.Equal(new[] { "front-springs", "rear-arb" }, proposal.Changes.Select(c => c.Control.Id));
            Assert.Equal(250, proposal.Changes[0].Proposed);
            Assert.True(proposal.Changes[0].WasClamped);
            Assert.Equal(32.5, proposal.Changes[1].Proposed);
            Assert.Equal(4, proposal.Warnings.Count);
            Assert.Contains(proposal.Warnings, w => w.Contains("turbo-boost"));
            Assert.Contains(proposal.Warnings, w => w.Contains("outside"));
        }

        [Fact]
        public void An_empty_changes_list_is_valid()
        {
            var proposal = SetupAgent.ParseReply("{\"summary\": \"Please say which corners.\", \"changes\": []}", LoadSample());

            Assert.Empty(proposal.Changes);
            Assert.Equal("Please say which corners.", proposal.Summary);
        }

        [Theory]
        [InlineData("")]
        [InlineData("I think you should soften the springs.")]
        [InlineData("{\"changes\": [}")]
        public void Replies_without_usable_json_are_rejected(string reply) =>
            Assert.Throws<FormatException>(() => SetupAgent.ParseReply(reply, LoadSample()));
    }

    public class OllamaClientTests
    {
        [Fact]
        public async Task Lists_installed_models()
        {
            var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
                "{\"models\": [{\"name\": \"qwen2.5:7b\"}, {\"name\": \"llama3.1:8b\"}]}"));
            using (var client = new OllamaClient(handler))
            {
                var models = await client.ListModelsAsync("localhost:11434");

                Assert.Equal(new[] { "llama3.1:8b", "qwen2.5:7b" }, models);
                Assert.Equal("http://localhost:11434/api/tags", handler.LastRequest.RequestUri.ToString());
            }
        }

        [Fact]
        public async Task Chat_sends_a_non_streaming_json_request_and_returns_the_content()
        {
            var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
                "{\"message\": {\"role\": \"assistant\", \"content\": \"{\\\"changes\\\": []}\"}, \"done\": true}"));
            using (var client = new OllamaClient(handler))
            {
                string reply = await client.ChatAsync("http://localhost:11434/", "llama3.1:8b",
                    new[] { ChatMessage.FromSystem("rules"), ChatMessage.FromUser("softer") });

                Assert.Equal("{\"changes\": []}", reply);

                var body = (Dictionary<string, object>)MiniJson.Parse(handler.LastBody);
                Assert.Equal("llama3.1:8b", body["model"]);
                Assert.Equal(false, body["stream"]);
                Assert.Equal("json", body["format"]);
                Assert.Equal(2, ((List<object>)body["messages"]).Count);
                Assert.Equal(HttpMethod.Post, handler.LastRequest.Method);
            }
        }

        [Fact]
        public async Task Ollama_errors_become_readable_exceptions()
        {
            var handler = new FakeHandler(_ => Json(HttpStatusCode.NotFound, "{\"error\": \"model 'x' not found\"}"));
            using (var client = new OllamaClient(handler))
            {
                var e = await Assert.ThrowsAsync<OllamaException>(() =>
                    client.ChatAsync(null, "x", new[] { ChatMessage.FromUser("hi") }));

                Assert.Contains("model 'x' not found", e.Message);
            }
        }

        [Fact]
        public async Task Connection_failures_say_how_to_fix_them()
        {
            var handler = new FakeHandler(_ => throw new HttpRequestException("refused"));
            using (var client = new OllamaClient(handler))
            {
                var e = await Assert.ThrowsAsync<OllamaException>(() => client.ListModelsAsync(null));

                Assert.Contains("ollama serve", e.Message);
            }
        }

        [Fact]
        public async Task A_missing_model_is_reported_before_sending()
        {
            using (var client = new OllamaClient(new FakeHandler(_ => Json(HttpStatusCode.OK, "{}"))))
            {
                await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync(null, "", new ChatMessage[0]));
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        private sealed class FakeHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

            public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

            public HttpRequestMessage LastRequest { get; private set; }
            public string LastBody { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastRequest = request;
                LastBody = request.Content != null ? await request.Content.ReadAsStringAsync() : null;
                return _respond(request);
            }
        }
    }
}
