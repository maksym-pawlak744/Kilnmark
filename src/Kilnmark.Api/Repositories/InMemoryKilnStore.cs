using Kilnmark.Api.Errors;
using Kilnmark.Api.Models;

namespace Kilnmark.Api.Repositories;

public interface IKilnStore
{
    Kiln AddKiln(CreateKilnRequest request);
    Kiln? GetKiln(Guid id);
    (IReadOnlyList<Kiln> Items, int Total) ListKilns(
        KilnStatus? status,
        KilnSize? size,
        string? room,
        string? q,
        int limit,
        int offset);
    Kiln? UpdateKiln(Guid id, UpdateKilnRequest request);
    bool DeleteKiln(Guid id);

    Firing AddFiring(Guid kilnId, CreateFiringRequest request);
    (IReadOnlyList<Firing> Items, int Total) ListFirings(Guid kilnId, FiringStatus? status);
    Firing? GetFiring(Guid kilnId, Guid firingId);
    Firing? UpdateFiring(Guid kilnId, Guid firingId, UpdateFiringRequest request);
    void SeedDemo();
    void Clear();
}

public sealed class InMemoryKilnStore : IKilnStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Kiln> _kilns = new();
    private readonly Dictionary<Guid, Firing> _firings = new();

    public Kiln AddKiln(CreateKilnRequest request)
    {
        ValidateKilnInput(
            request.Code,
            request.StudioRoom,
            request.MaxCone,
            request.ShelfCapacity,
            request.Notes);

        lock (_gate)
        {
            if (_kilns.Values.Any(k =>
                    string.Equals(k.Code, request.Code.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Kiln code '{request.Code.Trim()}' already exists.");
            }

            var kiln = new Kiln(
                Guid.NewGuid(),
                request.Code.Trim().ToUpperInvariant(),
                request.StudioRoom.Trim(),
                request.Size,
                request.Fuel,
                request.MaxCone,
                request.ShelfCapacity,
                KilnStatus.Idle,
                NormalizeOptional(request.Notes),
                DateTimeOffset.UtcNow);

            _kilns[kiln.Id] = kiln;
            return kiln;
        }
    }

    public Kiln? GetKiln(Guid id)
    {
        lock (_gate)
        {
            return _kilns.TryGetValue(id, out var kiln) ? kiln : null;
        }
    }

    public (IReadOnlyList<Kiln> Items, int Total) ListKilns(
        KilnStatus? status,
        KilnSize? size,
        string? room,
        string? q,
        int limit,
        int offset)
    {
        lock (_gate)
        {
            IEnumerable<Kiln> query = _kilns.Values;

            if (status is not null)
            {
                query = query.Where(k => k.Status == status);
            }

            if (size is not null)
            {
                query = query.Where(k => k.Size == size);
            }

            if (!string.IsNullOrWhiteSpace(room))
            {
                var roomFilter = room.Trim();
                query = query.Where(k =>
                    k.StudioRoom.Contains(roomFilter, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(q))
            {
                var needle = q.Trim();
                query = query.Where(k =>
                    k.Code.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || k.StudioRoom.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || (k.Notes?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            var filtered = query
                .OrderBy(k => k.StudioRoom, StringComparer.OrdinalIgnoreCase)
                .ThenBy(k => k.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return (filtered.Skip(offset).Take(limit).ToList(), filtered.Count);
        }
    }

    public Kiln? UpdateKiln(Guid id, UpdateKilnRequest request)
    {
        lock (_gate)
        {
            if (!_kilns.TryGetValue(id, out var existing))
            {
                return null;
            }

            var code = request.Code?.Trim().ToUpperInvariant() ?? existing.Code;
            var room = request.StudioRoom?.Trim() ?? existing.StudioRoom;
            var maxCone = request.MaxCone ?? existing.MaxCone;
            var shelves = request.ShelfCapacity ?? existing.ShelfCapacity;
            var notes = request.Notes is null ? existing.Notes : NormalizeOptional(request.Notes);

            ValidateKilnInput(code, room, maxCone, shelves, notes);

            if (_kilns.Values.Any(k =>
                    k.Id != id
                    && string.Equals(k.Code, code, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Kiln code '{code}' already exists.");
            }

            var updated = existing with
            {
                Code = code,
                StudioRoom = room,
                Size = request.Size ?? existing.Size,
                Fuel = request.Fuel ?? existing.Fuel,
                MaxCone = maxCone,
                ShelfCapacity = shelves,
                Status = request.Status ?? existing.Status,
                Notes = notes
            };

            _kilns[id] = updated;
            return updated;
        }
    }

    public bool DeleteKiln(Guid id)
    {
        lock (_gate)
        {
            if (!_kilns.Remove(id))
            {
                return false;
            }

            foreach (var firingId in _firings.Values.Where(f => f.KilnId == id).Select(f => f.Id).ToList())
            {
                _firings.Remove(firingId);
            }

            return true;
        }
    }

    public Firing AddFiring(Guid kilnId, CreateFiringRequest request)
    {
        ValidateFiringInput(
            request.Title,
            request.PotterName,
            request.Cone,
            request.ShelfCount,
            request.GlazeNotes);

        lock (_gate)
        {
            if (!_kilns.TryGetValue(kilnId, out var kiln))
            {
                throw new NotFoundException($"Kiln {kilnId} not found.");
            }

            if (kiln.Status == KilnStatus.Maintenance)
            {
                throw new ConflictException($"Kiln {kiln.Code} is in maintenance.");
            }

            EnsureFiringFitsKiln(kiln, request.Cone, request.ShelfCount);

            var now = DateTimeOffset.UtcNow;
            var firing = new Firing(
                Guid.NewGuid(),
                kilnId,
                request.Title.Trim(),
                request.PotterName.Trim(),
                request.Cone,
                request.ShelfCount,
                request.ScheduledOn,
                FiringStatus.Queued,
                NormalizeOptional(request.GlazeNotes),
                now,
                now);

            _firings[firing.Id] = firing;

            if (kiln.Status == KilnStatus.Idle)
            {
                _kilns[kilnId] = kiln with { Status = KilnStatus.Queued };
            }

            return firing;
        }
    }

    public (IReadOnlyList<Firing> Items, int Total) ListFirings(Guid kilnId, FiringStatus? status)
    {
        lock (_gate)
        {
            if (!_kilns.ContainsKey(kilnId))
            {
                throw new NotFoundException($"Kiln {kilnId} not found.");
            }

            IEnumerable<Firing> query = _firings.Values.Where(f => f.KilnId == kilnId);
            if (status is not null)
            {
                query = query.Where(f => f.Status == status);
            }

            var items = query
                .OrderBy(f => f.ScheduledOn)
                .ThenBy(f => f.CreatedAt)
                .ToList();

            return (items, items.Count);
        }
    }

    public Firing? GetFiring(Guid kilnId, Guid firingId)
    {
        lock (_gate)
        {
            if (!_kilns.ContainsKey(kilnId))
            {
                throw new NotFoundException($"Kiln {kilnId} not found.");
            }

            if (!_firings.TryGetValue(firingId, out var firing) || firing.KilnId != kilnId)
            {
                return null;
            }

            return firing;
        }
    }

    public Firing? UpdateFiring(Guid kilnId, Guid firingId, UpdateFiringRequest request)
    {
        lock (_gate)
        {
            if (!_kilns.TryGetValue(kilnId, out var kiln))
            {
                throw new NotFoundException($"Kiln {kilnId} not found.");
            }

            if (!_firings.TryGetValue(firingId, out var existing) || existing.KilnId != kilnId)
            {
                return null;
            }

            var title = request.Title?.Trim() ?? existing.Title;
            var potter = request.PotterName?.Trim() ?? existing.PotterName;
            var cone = request.Cone ?? existing.Cone;
            var shelves = request.ShelfCount ?? existing.ShelfCount;
            var scheduled = request.ScheduledOn ?? existing.ScheduledOn;
            var glaze = request.GlazeNotes is null
                ? existing.GlazeNotes
                : NormalizeOptional(request.GlazeNotes);
            var status = request.Status ?? existing.Status;

            ValidateFiringInput(title, potter, cone, shelves, glaze);
            EnsureFiringFitsKiln(kiln, cone, shelves);

            if (status is FiringStatus.Loading or FiringStatus.Firing or FiringStatus.Cooling)
            {
                EnsureNoOtherActiveFiring(kilnId, firingId);
            }

            var updated = existing with
            {
                Title = title,
                PotterName = potter,
                Cone = cone,
                ShelfCount = shelves,
                ScheduledOn = scheduled,
                Status = status,
                GlazeNotes = glaze,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            _firings[firingId] = updated;
            SyncKilnStatus(kilnId);
            return updated;
        }
    }

    public void SeedDemo()
    {
        lock (_gate)
        {
            if (_kilns.Count > 0)
            {
                return;
            }
        }

        var test = AddKiln(new CreateKilnRequest(
            "K-TEST",
            "Glaze Room",
            KilnSize.Test,
            KilnFuel.Electric,
            6,
            2,
            "Quick glaze tests."));

        AddKiln(new CreateKilnRequest(
            "K-GAS1",
            "Main Bay",
            KilnSize.Large,
            KilnFuel.Gas,
            10,
            8,
            "Reduction capable."));

        AddKiln(new CreateKilnRequest(
            "K-ELEC2",
            "Annex",
            KilnSize.Medium,
            KilnFuel.Electric,
            8,
            5,
            null));

        AddFiring(test.Id, new CreateFiringRequest(
            "Celadon cup tests",
            "Maya Chen",
            6,
            1,
            DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(1)),
            "Keep cone packs visible."));
    }

    public void Clear()
    {
        lock (_gate)
        {
            _kilns.Clear();
            _firings.Clear();
        }
    }

    private void SyncKilnStatus(Guid kilnId)
    {
        if (!_kilns.TryGetValue(kilnId, out var kiln) || kiln.Status == KilnStatus.Maintenance)
        {
            return;
        }

        var active = _firings.Values
            .Where(f => f.KilnId == kilnId)
            .Select(f => f.Status)
            .ToList();

        var next = KilnStatus.Idle;
        if (active.Any(s => s == FiringStatus.Firing))
        {
            next = KilnStatus.Firing;
        }
        else if (active.Any(s => s == FiringStatus.Cooling))
        {
            next = KilnStatus.Cooling;
        }
        else if (active.Any(s => s is FiringStatus.Queued or FiringStatus.Loading))
        {
            next = KilnStatus.Queued;
        }

        _kilns[kilnId] = kiln with { Status = next };
    }

    private void EnsureNoOtherActiveFiring(Guid kilnId, Guid firingId)
    {
        var busy = _firings.Values.Any(f =>
            f.KilnId == kilnId
            && f.Id != firingId
            && f.Status is FiringStatus.Loading or FiringStatus.Firing or FiringStatus.Cooling);

        if (busy)
        {
            throw new ConflictException("Another firing is already active in this kiln.");
        }
    }

    private static void EnsureFiringFitsKiln(Kiln kiln, int cone, int shelfCount)
    {
        if (cone > kiln.MaxCone)
        {
            throw new ValidationException(
                $"Cone {cone} exceeds kiln {kiln.Code} max cone {kiln.MaxCone}.");
        }

        if (shelfCount > kiln.ShelfCapacity)
        {
            throw new ValidationException(
                $"Shelf count {shelfCount} exceeds kiln capacity {kiln.ShelfCapacity}.");
        }
    }

    private static void ValidateKilnInput(
        string code,
        string studioRoom,
        int maxCone,
        int shelfCapacity,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ValidationException("Kiln code is required.");
        }

        if (code.Trim().Length > 20)
        {
            throw new ValidationException("Kiln code must be at most 20 characters.");
        }

        if (string.IsNullOrWhiteSpace(studioRoom))
        {
            throw new ValidationException("Studio room is required.");
        }

        if (studioRoom.Trim().Length > 80)
        {
            throw new ValidationException("Studio room must be at most 80 characters.");
        }

        if (maxCone is < 1 or > 14)
        {
            throw new ValidationException("MaxCone must be between 1 and 14.");
        }

        if (shelfCapacity is < 1 or > 20)
        {
            throw new ValidationException("ShelfCapacity must be between 1 and 20.");
        }

        if (notes is { Length: > 2000 })
        {
            throw new ValidationException("Notes must be at most 2000 characters.");
        }
    }

    private static void ValidateFiringInput(
        string title,
        string potterName,
        int cone,
        int shelfCount,
        string? glazeNotes)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ValidationException("Title is required.");
        }

        if (title.Trim().Length > 120)
        {
            throw new ValidationException("Title must be at most 120 characters.");
        }

        if (string.IsNullOrWhiteSpace(potterName))
        {
            throw new ValidationException("Potter name is required.");
        }

        if (potterName.Trim().Length > 80)
        {
            throw new ValidationException("Potter name must be at most 80 characters.");
        }

        if (cone is < 1 or > 14)
        {
            throw new ValidationException("Cone must be between 1 and 14.");
        }

        if (shelfCount is < 1 or > 20)
        {
            throw new ValidationException("ShelfCount must be between 1 and 20.");
        }

        if (glazeNotes is { Length: > 2000 })
        {
            throw new ValidationException("Glaze notes must be at most 2000 characters.");
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
