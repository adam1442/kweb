namespace Kweb.Matrix;

internal sealed record ComputeResult(FeaturesFile File, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings);

/// <summary>
/// Derives feature statuses from conformance results (SPEC section 6). The only source of a status other than
/// <c>not-supported</c> is a report whose candidate engine is kweb; Chromium-versus-Chromium reports prove the harness, not kweb.
/// </summary>
internal static class StatusComputer
{
    public const string KwebEngine = "kweb";

    private enum CaseState
    {
        NotRun,
        Pass,
        Fail,
        ExpectedFailure,
    }

    public static ComputeResult Compute(
        FeaturesFile input,
        IReadOnlyList<CaseInfo> cases,
        IReadOnlyDictionary<string, IReadOnlyList<string>> behaviours,
        IReadOnlyList<ReportInfo> reports)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        var states = new Dictionary<string, CaseState>(StringComparer.Ordinal);
        var verifiedOn = new Dictionary<string, string>(StringComparer.Ordinal);
        var links = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var covered = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal); // feature id -> behaviours with a passing case

        void Link(string caseId, IEnumerable<string> features)
        {
            foreach (string f in features)
            {
                string baseId = f.Split('#')[0];
                if (!links.TryGetValue(baseId, out SortedSet<string>? set))
                {
                    links[baseId] = set = new SortedSet<string>(StringComparer.Ordinal);
                }

                set.Add(caseId);
            }
        }

        foreach (CaseInfo c in cases)
        {
            Link(c.Id, c.Features);
        }

        var featureCases = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (CaseInfo c in cases)
        {
            featureCases[c.Id] = c.Features;
        }

        foreach (ReportInfo r in reports)
        {
            if (!string.Equals(r.CandidateEngine, KwebEngine, StringComparison.Ordinal))
            {
                warnings.Add($"{r.File}: ignored, the candidate engine is '{r.CandidateEngine}', not '{KwebEngine}'; only kweb runs can promote a status");
                continue;
            }

            string day = r.GeneratedAt.Length >= 10 ? r.GeneratedAt[..10] : r.GeneratedAt;
            foreach (ReportCaseInfo c in r.Cases)
            {
                if (c.Verdict == "unexpected-pass")
                {
                    errors.Add($"case '{c.Id}' is marked expected-failure but passes ({r.File}); remove the expected-failure marker so the matrix is promoted");
                }

                CaseState state = c.Verdict switch
                {
                    "pass" => CaseState.Pass,
                    "expected-failure" => CaseState.ExpectedFailure,
                    _ => CaseState.Fail,
                };
                states[c.Id] = states.TryGetValue(c.Id, out CaseState previous) ? Worst(previous, state) : state;
                verifiedOn[c.Id] = verifiedOn.TryGetValue(c.Id, out string? d) && string.CompareOrdinal(d, day) > 0 ? d : day;
                if (!featureCases.ContainsKey(c.Id))
                {
                    featureCases[c.Id] = c.Features;
                    Link(c.Id, c.Features);
                }
            }
        }

        var known = input.Features.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        var prefixes = FeatureKinds.All.Select(FeatureKinds.Prefix).ToHashSet(StringComparer.Ordinal);
        foreach (string linked in links.Keys.Order(StringComparer.Ordinal))
        {
            if (!known.Contains(linked) && prefixes.Contains(linked.Split(':')[0]))
            {
                errors.Add($"a conformance case links unknown feature id '{linked}' (cases: {string.Join(", ", links[linked])})");
            }
        }

        foreach ((string caseId, IReadOnlyList<string> features) in featureCases)
        {
            if (states.TryGetValue(caseId, out CaseState s) && s == CaseState.Pass)
            {
                foreach (string f in features.Where(f => f.Contains('#', StringComparison.Ordinal)))
                {
                    string[] parts = f.Split('#', 2);
                    if (!covered.TryGetValue(parts[0], out HashSet<string>? set))
                    {
                        covered[parts[0]] = set = new HashSet<string>(StringComparer.Ordinal);
                    }

                    set.Add(parts[1]);
                }
            }
        }

        var rows = new List<FeatureRow>(input.Features.Count);
        foreach (FeatureRow row in input.Features)
        {
            rows.Add(Derive(row, links, states, verifiedOn, behaviours, covered));
        }

        return new ComputeResult(input with { Counts = FeaturesFile.CountByKind(rows), Features = rows }, errors, warnings);
    }

    private static CaseState Worst(CaseState a, CaseState b) => Rank(a) >= Rank(b) ? a : b;

    private static int Rank(CaseState s) => s switch
    {
        CaseState.Fail => 3,
        CaseState.ExpectedFailure => 2,
        CaseState.NotRun => 1,
        _ => 0,
    };

    private static FeatureRow Derive(
        FeatureRow row,
        Dictionary<string, SortedSet<string>> links,
        Dictionary<string, CaseState> states,
        Dictionary<string, string> verifiedOn,
        IReadOnlyDictionary<string, IReadOnlyList<string>> behaviours,
        Dictionary<string, HashSet<string>> covered)
    {
        if (!links.TryGetValue(row.Id, out SortedSet<string>? linked) || linked.Count == 0)
        {
            return row with { Status = Statuses.NotSupported, Tests = [], Notes = "no conformance case is linked to this feature", LastVerified = null };
        }

        CaseState Of(string id) => states.TryGetValue(id, out CaseState s) ? s : CaseState.NotRun;
        string[] passing = [.. linked.Where(id => Of(id) == CaseState.Pass)];
        string[] failing = [.. linked.Where(id => Of(id) == CaseState.Fail)];
        string[] expectedFailing = [.. linked.Where(id => Of(id) == CaseState.ExpectedFailure)];
        string[] notRun = [.. linked.Where(id => Of(id) == CaseState.NotRun)];

        IReadOnlyList<string> documented = behaviours.TryGetValue(row.Id, out IReadOnlyList<string>? b) ? b : [];
        HashSet<string> done = covered.TryGetValue(row.Id, out HashSet<string>? c) ? c : [];
        string[] uncovered = [.. documented.Where(x => !done.Contains(x))];

        var notes = new List<string> { $"{linked.Count} linked case(s), {passing.Length} passing in kweb runs" };
        if (failing.Length > 0)
        {
            notes.Add("failing: " + string.Join(", ", failing));
        }

        if (expectedFailing.Length > 0)
        {
            notes.Add("expected-failure (known gap): " + string.Join(", ", expectedFailing));
        }

        if (notRun.Length > 0)
        {
            notes.Add("not run: " + string.Join(", ", notRun));
        }

        if (documented.Count == 0)
        {
            notes.Add("no documented behaviour list in behaviours.json, so the feature cannot be supported yet");
        }
        else if (uncovered.Length > 0)
        {
            notes.Add("behaviours without a passing case: " + string.Join(", ", uncovered));
        }

        string status;
        if (passing.Length == 0)
        {
            status = Statuses.NotSupported;
        }
        else if (passing.Length == linked.Count && documented.Count > 0 && uncovered.Length == 0)
        {
            status = Statuses.Supported;
            notes = [$"all {linked.Count} linked case(s) pass; all {documented.Count} documented behaviour(s) covered"];
        }
        else
        {
            status = Statuses.Partial;
        }

        string? last = status == Statuses.NotSupported ? null : linked.Where(verifiedOn.ContainsKey).Select(id => verifiedOn[id]).Max(StringComparer.Ordinal);
        return row with { Status = status, Tests = [.. linked], Notes = string.Join("; ", notes), LastVerified = last };
    }
}
