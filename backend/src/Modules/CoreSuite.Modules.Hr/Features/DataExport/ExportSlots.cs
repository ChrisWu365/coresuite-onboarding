namespace CoreSuite.Modules.Hr.Features.DataExport;

public enum SlotOutcome
{
    Taken,
    CompanyRunning,
    Full,
    Replaced,
}

/// <param name="Outcome">Whether a place was taken.</param>
/// <param name="Replaced">The waiting export of the company this one took the place of.</param>
public sealed record SlotReservation(SlotOutcome Outcome, Guid? Replaced);

/// <summary>
/// The places of the exports on this server (AC-51.20): two at once, one per company, nobody waits. In memory: a restart
/// ends every export anyway.
/// </summary>
public sealed class ExportSlots(TimeProvider time)
{
    public const int Places = 2;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Place> _places = new(StringComparer.Ordinal);

    public SlotReservation Reserve(string tenantId, Guid exportId)
    {
        lock (_gate)
        {
            Forget();
            var held = _places.GetValueOrDefault(tenantId);
            if (held is { Running: true })
            {
                return new SlotReservation(SlotOutcome.CompanyRunning, null);
            }

            if (held is null && _places.Count >= Places)
            {
                return new SlotReservation(SlotOutcome.Full, null);
            }

            _places[tenantId] = new Place(exportId, Running: false, time.GetUtcNow() + DataExports.DataExport.StartWindow) { Before = held };
            return new SlotReservation(SlotOutcome.Taken, held?.ExportId);
        }
    }

    /// <summary>
    /// Gives a place back that was taken for a request that did not succeed: to the newest export before it that was recorded
    /// and whose own time has not passed, with that time.
    /// </summary>
    public void Undo(string tenantId, Guid exportId)
    {
        lock (_gate)
        {
            if (_places.GetValueOrDefault(tenantId) is not { Running: false } held || held.ExportId != exportId)
            {
                return;
            }

            var before = held.Before;
            while (before is not null && !(before.Recorded && before.Until >= time.GetUtcNow()))
            {
                before = before.Before;
            }

            if (before is null)
            {
                _places.Remove(tenantId);
            }
            else
            {
                _places[tenantId] = before;
            }
        }
    }

    /// <summary>
    /// The export of this place is now recorded, so it may get the place back. False when another request has taken the place
    /// meanwhile.
    /// </summary>
    public bool Confirm(string tenantId, Guid exportId)
    {
        lock (_gate)
        {
            if (_places.GetValueOrDefault(tenantId) is not { } held || held.ExportId != exportId)
            {
                return false;
            }

            // Recording it ended the earlier ones.
            (held.Recorded, held.Before) = (true, null);
            return true;
        }
    }

    /// <summary>Whether the company's place is this export's, waiting or running.</summary>
    public bool Holds(string tenantId, Guid exportId)
    {
        lock (_gate)
        {
            return _places.GetValueOrDefault(tenantId)?.ExportId == exportId;
        }
    }

    /// <summary>Whether this export is being downloaded from this server now.</summary>
    public bool IsRunning(string tenantId, Guid exportId)
    {
        lock (_gate)
        {
            return _places.GetValueOrDefault(tenantId) is { Running: true } held && held.ExportId == exportId;
        }
    }

    public SlotOutcome Start(string tenantId, Guid exportId)
    {
        lock (_gate)
        {
            Forget();
            var held = _places.GetValueOrDefault(tenantId);
            if (held is not null && (held.Running || held.ExportId != exportId))
            {
                return SlotOutcome.Replaced;
            }

            // Without a reservation (a restart since the code) a free place is as good.
            if (held is null && _places.Count >= Places)
            {
                return SlotOutcome.Full;
            }

            _places[tenantId] = new Place(exportId, Running: true, DateTimeOffset.MaxValue);
            return SlotOutcome.Taken;
        }
    }

    public void Release(string tenantId, Guid exportId)
    {
        lock (_gate)
        {
            if (_places.GetValueOrDefault(tenantId)?.ExportId == exportId)
            {
                _places.Remove(tenantId);
            }
        }
    }

    private void Forget()
    {
        var now = time.GetUtcNow();
        foreach (var (tenant, _) in _places.Where(place => place.Value.Until < now).ToList())
        {
            _places.Remove(tenant);
        }
    }

    private sealed record Place(Guid ExportId, bool Running, DateTimeOffset Until)
    {
        public bool Recorded { get; set; }

        /// <summary>The waiting place of the company this one replaced.</summary>
        public Place? Before { get; set; }
    }
}
