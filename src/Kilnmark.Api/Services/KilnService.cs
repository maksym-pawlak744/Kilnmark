using Kilnmark.Api.Errors;
using Kilnmark.Api.Models;
using Kilnmark.Api.Repositories;

namespace Kilnmark.Api.Services;

public sealed class KilnService(IKilnStore store)
{
    public Kiln CreateKiln(CreateKilnRequest request) => store.AddKiln(request);

    public Kiln GetKiln(Guid id) =>
        store.GetKiln(id) ?? throw new NotFoundException($"Kiln {id} not found.");

    public KilnListResponse ListKilns(
        KilnStatus? status,
        KilnSize? size,
        string? room,
        string? q,
        int limit,
        int offset)
    {
        limit = Math.Clamp(limit, 1, 100);
        offset = Math.Max(offset, 0);
        var (items, total) = store.ListKilns(status, size, room, q, limit, offset);
        return new KilnListResponse(items, total, limit, offset);
    }

    public Kiln UpdateKiln(Guid id, UpdateKilnRequest request) =>
        store.UpdateKiln(id, request) ?? throw new NotFoundException($"Kiln {id} not found.");

    public void DeleteKiln(Guid id)
    {
        if (!store.DeleteKiln(id))
        {
            throw new NotFoundException($"Kiln {id} not found.");
        }
    }

    public Firing CreateFiring(Guid kilnId, CreateFiringRequest request) =>
        store.AddFiring(kilnId, request);

    public FiringListResponse ListFirings(Guid kilnId, FiringStatus? status)
    {
        var (items, total) = store.ListFirings(kilnId, status);
        return new FiringListResponse(items, total);
    }

    public Firing GetFiring(Guid kilnId, Guid firingId) =>
        store.GetFiring(kilnId, firingId)
        ?? throw new NotFoundException($"Firing {firingId} not found.");

    public Firing UpdateFiring(Guid kilnId, Guid firingId, UpdateFiringRequest request) =>
        store.UpdateFiring(kilnId, firingId, request)
        ?? throw new NotFoundException($"Firing {firingId} not found.");
}
