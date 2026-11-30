extern alias messaging;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Dtos = messaging::Knock.Messaging.Api.Modules.Notices.Dtos;

namespace Knock.UnitTest.Messaging;

/// <summary>Spec 044, enmienda 2026-11-27 (CA-E01): un aviso ajeno y uno inexistente son indistinguibles al marcarlos como leídos.</summary>
public sealed partial class Spec044AvisosTests
{
    [Fact]
    public async Task MarkRead_AnotherPeoplesNoticeAndAnUnknownOne_AnswerTheSame_CA_044_E01()
    {
        var store = StoreWith(0, others: 1);

        var foreign = await MarkAndReadAsync(store, Id(1000));
        var unknown = await MarkAndReadAsync(store, Id(777));

        foreign.Status.Should().Be(StatusCodes.Status404NotFound);
        unknown.Status.Should().Be(foreign.Status);
        unknown.ContentType.Should().Be(foreign.ContentType);
        unknown.Body.Should().Be(foreign.Body);
        foreign.Body.Should().NotContain(Id(1000)).And.NotContain(_other);
        store.Notices.Single().Read.Should().BeFalse();
    }

    private static async Task<(int Status, string? ContentType, string Body)> MarkAndReadAsync(FakeStore store, string id)
    {
        var controller = Avisos(store);
        var context = controller.ControllerContext.HttpContext;
        context.RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        context.Response.Body = new MemoryStream();

        await controller.MarkRead(new Dtos.MarkNoticeReadRequest { Id = id }, CancellationToken.None);

        context.Response.Body.Position = 0;
        var problem = JsonNode.Parse(await ReadAsync(context.Response.Body))!.AsObject();
        problem.Remove("traceId");
        problem.Remove("correlationId");
        return (context.Response.StatusCode, context.Response.ContentType, problem.ToJsonString());
    }
}
