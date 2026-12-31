using Factory.Domains;

namespace Factory.Business;

// Proposed notes enter decision memory only after a person approves them.
// Reverting a note changes its visibility without changing any work verdict.
public sealed record ProjectDecisionProposal(Guid Id, Guid ProjectId, string Topic, string Decision,
    string Reason, string Status, DateTimeOffset CreatedAt, DateTimeOffset? AppliedAt = null);

public static class ProjectDecisionRules
{
    public static void Validate(string topic, string decision, string reason)
    {
        if (string.IsNullOrWhiteSpace(topic) || topic.Length > 200 || decision is not ("accepted" or "rejected" or "open") ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 4000) throw new DomainException("Invalid project decision.");
    }
}

public sealed class ProjectDecisionNotes(IDocumentStore store, FactoryService factory)
{
    public async Task<ProjectDecisionProposal> Propose(Guid projectId, string topic, string decision, string reason, CancellationToken ct)
    {
        await factory.Project(projectId, ct);
        ProjectDecisionRules.Validate(topic, decision, reason);
        var proposal = new ProjectDecisionProposal(Guid.NewGuid(), projectId, topic.Trim(), decision, reason.Trim(),
            "pending", DateTimeOffset.UtcNow);
        await store.Save("copilot-project-decision", proposal.Id.ToString(), proposal, 0, ct);
        return proposal;
    }

    public async Task<ProjectDecisionProposal[]> List(Guid projectId, CancellationToken ct)
    {
        await factory.Project(projectId, ct);
        return (await store.List<ProjectDecisionProposal>("copilot-project-decision", ct)).Select(x => x.Value)
            .Where(x => x.ProjectId == projectId).OrderByDescending(x => x.CreatedAt).ToArray();
    }

    public async Task<ProjectDecisionProposal> Decide(Guid id, bool undo, bool reject, CancellationToken ct)
    {
        var item = await store.Get<ProjectDecisionProposal>("copilot-project-decision", id.ToString(), ct)
            ?? throw new KeyNotFoundException();
        var proposal = item.Value;
        await factory.Project(proposal.ProjectId, ct);
        ProjectDecisionProposal next;
        if (reject && !undo && proposal.Status == "pending") next = proposal with { Status = "rejected" };
        else if (!reject && !undo && proposal.Status == "pending")
            next = proposal with { Status = "applied", AppliedAt = DateTimeOffset.UtcNow };
        else if (!reject && undo && proposal.Status == "applied") next = proposal with { Status = "reverted" };
        else throw new DomainException("This decision proposal cannot be changed.");
        await store.Save("copilot-project-decision", id.ToString(), next, item.Revision, ct);
        return next;
    }
}
