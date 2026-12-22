using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SSSKL.Infrastructure.Services.WhatsApp;

namespace SSSKL.Infrastructure.Test.Services.WhatsApp;

[TestClass]
public class WhatsAppCloudSenderTests
{
    public TestContext TestContext { get; set; } = null!;

    private readonly List<HttpRequestMessage> _requests = [];
    private readonly List<string> _bodies = [];
    private HttpStatusCode _status = HttpStatusCode.OK;
    private string _body = """{"messaging_product":"whatsapp","contacts":[{"input":"31612345678","wa_id":"31612345678"}],"messages":[{"id":"wamid.ABC"}]}""";
    private HttpClient? _http;

    [TestCleanup]
    public void Cleanup() => _http?.Dispose();

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(request);
    }

    private WhatsAppCloudSender CreateSender(WhatsAppOptions? options = null)
    {
        _http = new HttpClient(new StubHandler(async request =>
        {
            _requests.Add(request);
            _bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync());
            return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
        }));
        return new WhatsAppCloudSender(_http, Options.Create(options ?? new WhatsAppOptions
        {
            AccessToken = "token",
            PhoneNumberId = "1234567890"
        }), NullLogger<WhatsAppCloudSender>.Instance);
    }

    [TestMethod]
    public async Task Send_PostsTheTemplateWithItsParameters()
    {
        var sender = CreateSender();

        var result = await sender.SendPaymentRequestAsync("+31612345678", ["Anna", "€ 12,50", "€ -12,50"], TestContext.CancellationToken);

        result.Success.Should().BeTrue();
        result.MessageId.Should().Be("wamid.ABC");
        var request = _requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri!.ToString().Should().Be("https://graph.facebook.com/v24.0/1234567890/messages");
        request.Headers.Authorization!.ToString().Should().Be("Bearer token");

        using var json = JsonDocument.Parse(_bodies.Single());
        var root = json.RootElement;
        root.GetProperty("messaging_product").GetString().Should().Be("whatsapp");
        root.GetProperty("to").GetString().Should().Be("31612345678");
        root.GetProperty("type").GetString().Should().Be("template");
        var template = root.GetProperty("template");
        template.GetProperty("name").GetString().Should().Be("betaalverzoek");
        template.GetProperty("language").GetProperty("code").GetString().Should().Be("nl");
        var component = template.GetProperty("components").EnumerateArray().Single();
        component.GetProperty("type").GetString().Should().Be("body");
        component.GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("text").GetString())
            .Should().Equal("Anna", "€ 12,50", "€ -12,50");
    }

    [TestMethod]
    public async Task Send_WhenMetaRefuses_ExplainsTheErrorCode()
    {
        _status = HttpStatusCode.BadRequest;
        _body = """{"error":{"message":"(#132001) Template name does not exist in the translation","type":"OAuthException","code":132001}}""";
        var sender = CreateSender();

        var result = await sender.SendPaymentRequestAsync("+31612345678", ["Anna", "€ 1,00", "€ -1,00"], TestContext.CancellationToken);

        result.Success.Should().BeFalse();
        result.Error.Should().Contain("template bestaat niet");
    }

    [TestMethod]
    public async Task Send_WhenNotConfigured_SendsNothing()
    {
        var sender = CreateSender(new WhatsAppOptions());

        var result = await sender.SendPaymentRequestAsync("+31612345678", ["Anna"], TestContext.CancellationToken);

        sender.IsConfigured.Should().BeFalse();
        result.Success.Should().BeFalse();
        _requests.Should().BeEmpty();
    }

    [TestMethod]
    public void Clean_RemovesLineBreaksAndRunsOfSpaces()
    {
        WhatsAppCloudSender.Clean("Anna\nde  Vries\t").Should().Be("Anna de Vries");
    }

    [TestMethod]
    public void Describe_UnknownCode_NamesIt()
    {
        WhatsAppCloudSender.Describe(new WhatsAppCloudSender.GraphError("x", 999)).Should().Contain("999");
        WhatsAppCloudSender.Describe(null).Should().Be("WhatsApp heeft het bericht geweigerd.");
    }
}
