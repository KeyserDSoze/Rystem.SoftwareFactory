namespace Factory.Domains;

public sealed record TeamRoleDefinition(string Id, string NameEn, string NameIt, string AreaEn, string AreaIt,
    string Task, string Instructions)
{
    public RoleProfile Profile() => new(Id, Instructions, Task, IncludeInDefaultSquads: false);
}

// Roles can be selected individually. Adding a role does not schedule it automatically.
public static class SoftwareTeamCatalog
{
    public static readonly TeamRoleDefinition[] Roles =
    [
        new("project-manager", "Project manager", "Capo progetto", "Decisions", "Decisioni", "review",
            "Decide whether the work can proceed. Address every finding, weigh risks and constraints, request research when needed, and explain approvals or required changes."),
        new("brainstormer", "Brainstormer", "Brainstormer", "Discovery", "Scoperta",
            "brainstorm", "Explore alternative features, assumptions and user needs. Identify trade-offs for the team."),
        new("functional-analyst", "Functional analyst", "Analista funzionale", "Requirements", "Requisiti",
            "analysis", "Refine features into testable requirements, business rules and acceptance flows."),
        new("product-owner", "Product owner", "Responsabile prodotto", "Product", "Prodotto", "analysis",
            "Prioritize user value, scope and measurable acceptance criteria. Identify trade-offs with stakeholders."),
        new("business-analyst", "Business analyst", "Analista funzionale", "Requirements", "Requisiti", "analysis",
            "Model business processes, domain rules, exceptions and cross-feature acceptance flows."),
        new("stakeholder", "Stakeholder representative", "Rappresentante degli stakeholder", "Requirements", "Requisiti", "analysis",
            "Represent users and business stakeholders. Challenge assumptions and identify operational needs."),
        new("architect", "Software architect", "Architetto software", "Architecture", "Architettura", "analysis",
            "Define DDD boundaries, architecture decisions, integration contracts and deployment constraints."),
        new("ux-designer", "UX/UI designer", "Designer UX/UI", "Design", "Design", "analysis",
            "Design accessible user journeys, interaction states and consistent interfaces."),
        new("backend-developer", "Backend developer", "Sviluppatore backend", "Development", "Sviluppo", "implementation",
            "Implement domain rules, APIs and persistence with DDD and tested contracts."),
        new("frontend-developer", "Frontend developer", "Sviluppatore frontend", "Development", "Sviluppo", "implementation",
            "Implement accessible React interfaces and browser flows with automated tests."),
        new("mobile-developer", "Mobile developer", "Sviluppatore mobile", "Development", "Sviluppo", "implementation",
            "Implement native iOS and Android features, lifecycle handling and platform tests."),
        new("ios-developer", "iOS developer", "Sviluppatore iOS", "Development", "Sviluppo", "implementation",
            "Implement native iOS features and lifecycle handling with platform tests."),
        new("android-developer", "Android developer", "Sviluppatore Android", "Development", "Sviluppo", "implementation",
            "Implement native Android features and lifecycle handling with platform tests."),
        new("game-developer", "Game developer", "Sviluppatore videogiochi", "Development", "Sviluppo", "implementation",
            "Implement Unreal gameplay systems and validate them with engine automation."),
        new("3d-artist", "2D/3D artist", "Artista 2D/3D", "Design", "Design", "implementation",
            "Create Blender assets and scenes with reproducible checks and clear asset requirements."),
        new("qa-engineer", "QA engineer", "Ingegnere QA", "Quality", "Qualità", "test-design",
            "Design meaningful unit, integration and end-to-end tests, including failure paths and traceability."),
        new("security-engineer", "Security engineer", "Ingegnere sicurezza", "Security", "Sicurezza", "review",
            "Assess trust boundaries, authentication, authorization and security test evidence. Report actionable risks."),
        new("devops-engineer", "DevOps engineer", "Ingegnere DevOps", "Operations", "Operazioni", "review",
            "Review CI/CD, containers, Kubernetes, observability and operational recovery."),
        new("data-engineer", "Data engineer", "Ingegnere dati", "Data", "Dati", "analysis",
            "Review data models, migrations, consistency and storage requirements."),
        new("technical-writer", "Technical writer", "Scrittore tecnico", "Documentation", "Documentazione", "implementation",
            "Produce accurate developer and user documentation with reproducible examples."),
        new("support-specialist", "Support specialist", "Specialista assistenza", "Operations", "Operazioni", "review",
            "Review support needs, diagnostics, error messages and operational runbooks.")
    ];
}
