using System.Text.RegularExpressions;

namespace Factory.Domains;

public sealed record StakeholderPersona(string Id, string Name, string Role, string[] Goals, string[] Constraints);
public sealed record ProjectStakeholders(StakeholderPersona[] Personas)
{
    public void Validate()
    {
        if (Personas is null || Personas.Length > 12 || Personas.Any(p => p is null ||
            string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 64 || !Regex.IsMatch(p.Id, "^[a-z0-9]+(?:-[a-z0-9]+)*$") ||
            string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 120 || string.IsNullOrWhiteSpace(p.Role) || p.Role.Length > 240 ||
            !ValidItems(p.Goals) || !ValidItems(p.Constraints)) ||
            Personas.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != Personas.Length ||
            Personas.Sum(p => p.Id.Length + p.Name.Length + p.Role.Length + p.Goals.Sum(x => x.Length) +
                p.Constraints.Sum(x => x.Length)) > 6000)
            throw new DomainException("Use up to 12 unique stakeholder personas with valid IDs and at most 6000 text characters.");
    }

    private static bool ValidItems(string[]? items) => items is not null && items.Length <= 5 &&
        items.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 200);
}
