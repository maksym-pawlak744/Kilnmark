using Kilnmark.Api.Models;
using Kilnmark.Api.Services;

namespace Kilnmark.Api.Endpoints;

public static class KilnEndpoints
{
    public static RouteGroupBuilder MapKilnEndpoints(this IEndpointRouteBuilder app)
    {
        var kilns = app.MapGroup("/api/v1/kilns").WithTags("Kilns");

        kilns.MapPost("/", (CreateKilnRequest request, KilnService service) =>
            {
                var kiln = service.CreateKiln(request);
                return Results.Created($"/api/v1/kilns/{kiln.Id}", kiln);
            })
            .WithName("CreateKiln")
            .WithSummary("Add a studio kiln");

        kilns.MapGet("/", (
                KilnStatus? status,
                KilnSize? size,
                string? room,
                string? q,
                int? limit,
                int? offset,
                KilnService service) =>
            Results.Ok(service.ListKilns(
                status,
                size,
                room,
                q,
                limit ?? 50,
                offset ?? 0)))
            .WithName("ListKilns")
            .WithSummary("List kilns with optional filters");

        kilns.MapGet("/{kilnId:guid}", (Guid kilnId, KilnService service) =>
                Results.Ok(service.GetKiln(kilnId)))
            .WithName("GetKiln")
            .WithSummary("Get a kiln by id");

        kilns.MapPatch("/{kilnId:guid}", (Guid kilnId, UpdateKilnRequest request, KilnService service) =>
                Results.Ok(service.UpdateKiln(kilnId, request)))
            .WithName("UpdateKiln")
            .WithSummary("Update a kiln");

        kilns.MapDelete("/{kilnId:guid}", (Guid kilnId, KilnService service) =>
            {
                service.DeleteKiln(kilnId);
                return Results.NoContent();
            })
            .WithName("DeleteKiln")
            .WithSummary("Delete a kiln and its firings");

        kilns.MapPost("/{kilnId:guid}/firings", (
                Guid kilnId,
                CreateFiringRequest request,
                KilnService service) =>
            {
                var firing = service.CreateFiring(kilnId, request);
                return Results.Created(
                    $"/api/v1/kilns/{kilnId}/firings/{firing.Id}",
                    firing);
            })
            .WithName("CreateFiring")
            .WithSummary("Queue a firing on a kiln");

        kilns.MapGet("/{kilnId:guid}/firings", (
                Guid kilnId,
                FiringStatus? status,
                KilnService service) =>
                Results.Ok(service.ListFirings(kilnId, status)))
            .WithName("ListFirings")
            .WithSummary("List firings for a kiln");

        kilns.MapGet("/{kilnId:guid}/firings/{firingId:guid}", (
                Guid kilnId,
                Guid firingId,
                KilnService service) =>
                Results.Ok(service.GetFiring(kilnId, firingId)))
            .WithName("GetFiring")
            .WithSummary("Get one firing");

        kilns.MapPatch("/{kilnId:guid}/firings/{firingId:guid}", (
                Guid kilnId,
                Guid firingId,
                UpdateFiringRequest request,
                KilnService service) =>
                Results.Ok(service.UpdateFiring(kilnId, firingId, request)))
            .WithName("UpdateFiring")
            .WithSummary("Update firing details or status");

        return kilns;
    }
}
