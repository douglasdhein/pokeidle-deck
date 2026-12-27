using System.Globalization;

namespace PokeIdleDeck.Services;

// A closed panel is distinct from a missing game or a disabled voting system.
// Only the former can keep a previously observed cooldown for this document.
internal readonly record struct VoteReading(int? Seconds)
{
    internal static VoteReading? Parse(string? json) => json switch
    {
        "\"closed\"" => new VoteReading(null),
        { Length: > 0 and <= 5 } when int.TryParse(json, NumberStyles.None, CultureInfo.InvariantCulture,
            out var seconds) && seconds <= 86_400 => new VoteReading(seconds),
        _ => null
    };
}

// One clock per browser document. The game can leave the same rounded text
// on screen for the whole life of its modal. Re-reading it must not add time.
internal sealed class VoteCountdown
{
    private DateTimeOffset? _deadline;
    private int? _lastPanelSeconds;

    internal void Reset()
    {
        _deadline = null;
        _lastPanelSeconds = null;
    }

    internal int? Remaining(DateTimeOffset now) => _deadline is { } end
        ? Math.Max(0, (int)Math.Ceiling((end - now).TotalSeconds)) : null;

    internal void Observe(VoteReading? reading, DateTimeOffset now)
    {
        if (reading is not { } value)
        {
            Reset();
            return;
        }
        if (value.Seconds is not { } seconds)
        {
            if (_lastPanelSeconds == 0) _deadline = null;
            _lastPanelSeconds = null;
            return;
        }
        if (seconds != _lastPanelSeconds) _deadline = now.AddSeconds(seconds);
        _lastPanelSeconds = seconds;
    }
}
