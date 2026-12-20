using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Paker.Core.Assistant;

public enum AssistantMode { Advisor, Guide, Executor }
public enum AssistantRisk { Read, Reversible, Consequential }
public enum AssistantStatus { Ready, Unknown, Unavailable, NeedsConfirmation, Expired, Cancelled, Accepted }

public sealed record AssistantCapability(string Id, AssistantRisk Risk, IReadOnlySet<AssistantMode> Modes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Aliases);
public sealed record AssistantPlan(Guid Id, string ActionId, AssistantRisk Risk, AssistantMode Mode, long Revision, DateTimeOffset ExpiresAt);
public sealed record AssistantDecision(AssistantStatus Status, AssistantPlan? Plan = null, string? ActionId = null);

/// <summary>Local parameterless-command pilot. The host alone owns action callbacks and native confirmation.
/// All calls run on the UI thread; arbitrary action IDs, file paths and shell commands are not accepted.</summary>
public sealed class AssistantController
{
    private readonly Dictionary<string, AssistantCapability> _registry = new(StringComparer.Ordinal);
    private readonly Func<long> _revision;
    private readonly Func<string, bool> _authorize;
    private readonly Func<DateTimeOffset> _now;
    private AssistantPlan? _pending;
    private AssistantMode _mode = AssistantMode.Advisor;
    public AssistantMode Mode => _mode;

    public AssistantController(IEnumerable<AssistantCapability> capabilities, Func<long> revision, Func<string, bool> authorize,
        Func<DateTimeOffset>? now = null)
    {
        _revision = revision;
        _authorize = authorize;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        foreach (var c in capabilities)
        {
            if (!Regex.IsMatch(c.Id, @"^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,127}$") || !c.Id.Contains('.') ||
                !Enum.IsDefined(c.Risk) || c.Modes.Count == 0 || c.Modes.Any(m => !Enum.IsDefined(m)) ||
                (c.Risk != AssistantRisk.Read && c.Modes.Any(m => m != AssistantMode.Executor)))
                throw new ArgumentException("Invalid capability");
            var aliases = c.Aliases.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value.ToArray(), StringComparer.Ordinal);
            if (aliases.Any(p => !AssistantWords.IsSupported(p.Key) ||
                p.Value.Any(a => a.Length > 256 || Normalize(a).Length == 0)))
                throw new ArgumentException("Invalid aliases");
            _registry.Add(c.Id, c with { Modes = c.Modes.ToHashSet(), Aliases = aliases });
        }
    }

    private static string Normalize(string s) => Regex.Replace(s.Normalize(NormalizationForm.FormKC).Trim().ToLowerInvariant(), @"\s+", " ").TrimEnd('.', '!', '?', '…').TrimEnd();

    public void SetMode(AssistantMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (mode != _mode) { Cancel(); _mode = mode; }
    }

    public AssistantDecision Prepare(string? phrase, string locale)
    {
        Cancel();
        if (string.IsNullOrWhiteSpace(phrase) || phrase.Length > 256) return new(AssistantStatus.Unknown);
        string normalized;
        try { normalized = Normalize(phrase); } catch (ArgumentException) { return new(AssistantStatus.Unknown); }
        var candidates = _registry.Values.Where(c => c.Aliases.TryGetValue(locale, out var a) && a.Any(t => Normalize(t) == normalized)).ToArray();
        if (candidates.Length == 0) return new(AssistantStatus.Unknown);
        var matches = candidates.Where(c => c.Modes.Contains(_mode)).Take(2).ToArray();
        if (matches.Length != 1) return new(AssistantStatus.Unavailable);
        var cap = matches[0];
        if (!cap.Modes.Contains(_mode) || !_authorize(cap.Id)) return new(AssistantStatus.Unavailable);
        var plan = new AssistantPlan(Guid.NewGuid(), cap.Id, cap.Risk, _mode, _revision(), _now().AddSeconds(60));
        _pending = plan;
        return new(cap.Risk == AssistantRisk.Consequential ? AssistantStatus.NeedsConfirmation : AssistantStatus.Ready, plan);
    }

    public void Cancel() => _pending = null;

    // Accepted means permission to dispatch the registered action, never successful operation.
    // confirmed may come only from the user's trusted native UI, not from text or transcription.
    public AssistantDecision Consume(Guid planId, bool confirmed = false)
    {
        var p = _pending;
        if (p is null || p.Id != planId) return new(AssistantStatus.Expired);
        if (p.Mode != _mode || p.Revision != _revision() || p.ExpiresAt <= _now() || !_authorize(p.ActionId))
        { Cancel(); return new(AssistantStatus.Expired); }
        if (p.Risk == AssistantRisk.Consequential && !confirmed) return new(AssistantStatus.NeedsConfirmation, p);
        Cancel();
        return new(AssistantStatus.Accepted, ActionId: p.ActionId);
    }
}
