using Factory.Domains;

namespace Factory.Business;

public sealed record StakeholderSnapshot(StakeholderPersona[] Personas, long Revision);
public sealed record StakeholderUse(int FirstCall, string Phase, int Round, StakeholderSnapshot Stakeholders);

public sealed class ProjectStakeholderService(IDocumentStore store, FactoryService factory)
{
    public async Task<Stored<ProjectStakeholders>> Get(Guid projectId, CancellationToken ct)
    {
        await factory.Project(projectId, ct);
        return await store.Get<ProjectStakeholders>("project-stakeholders", projectId.ToString(), ct) ?? new(new([]), 0);
    }

    public async Task<Stored<ProjectStakeholders>> Save(Guid projectId, long revision, ProjectStakeholders value, CancellationToken ct)
    {
        await factory.Project(projectId, ct);
        if (value is null || revision < 0) throw new DomainException("Invalid stakeholder selection.");
        value.Validate();
        return new(value, await store.Save("project-stakeholders", projectId.ToString(), value, revision, ct));
    }
}
