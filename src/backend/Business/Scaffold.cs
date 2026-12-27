using Factory.Domains;
using System.Text.Json;

namespace Factory.Business;

public static class Scaffold
{
    public static IEnumerable<Feature> Flatten(IEnumerable<Feature> features)
    {
        foreach (var feature in features)
        {
            yield return feature;
            foreach (var child in Flatten(feature.Children)) yield return child;
        }
    }

    public static Artifact[] Generate(SoftwareProject project, string language = "en")
    {
        List<Artifact> files = [];
        void Add(string path, string content) => files.Add(new(path, content));
        var assembly = typeof(Scaffold).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith("SpecKit/", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            Add(resource["SpecKit/".Length..].Replace('\\', '/'), reader.ReadToEnd());
        }
        files.RemoveAll(f => f.Path is ".specify/memory/constitution.md" or ".specify/feature.json");
        Add(".specify/memory/constitution.md", "# Constitution\n\n- Domain Driven Design\n- Test Driven Development\n- Trace requirements to tests and evidence\n");
        Add("AGENTS.md", $"# {project.Name}\n\nUse DDD and TDD. Read adr/, specs/ and docs/ before changes. Run the tests and record evidence. Keep secrets out of the repository.\n");
        Add("README.md", $"# {project.Name}\n\n{project.Brief}\n\nSee specs/ for requirements and docs/ for architecture.\n");
        foreach (var folder in new[] { "adr", "docker", "infra/kubernetes", "docs", "guides", "quality", "reports", "specs", "src", "vapt", "tests" })
            Add($"{folder}/README.md", $"# {folder}\n\nProject artifacts for {folder}.\n");
        Add("adr/001-architecture.md", "# Architecture\n\nUse Domain, Business, Infrastructures and Applications layers. Keep domain rules independent of infrastructure.\n");
        Add("specs/constitution.md", "# Constitution\n\n- Domain Driven Design\n- Test Driven Development\n- Trace requirements to tests and evidence\n");
        var featureIndex = 0;
        foreach (var feature in Flatten(project.Features))
        {
            var root = $"specs/{++featureIndex:000}-{feature.Id}";
            Add($"{root}/spec.md", $"# {feature.Name}\n\n## Requirement\n\n{feature.Description}\n\n## Acceptance criteria\n\n" +
                string.Join("\n", (feature.AcceptanceCriteria ?? []).Select(c => "- " + c)) + "\n");
            Add($"{root}/plan.md", $"# Plan for {feature.Name}\n\nIdentify domain rules, application operations, infrastructure ports and tests.\n");
            Add($"{root}/tasks.md", $"- [ ] Define acceptance criteria for {feature.Name}\n- [ ] Write failing tests\n- [ ] Implement behavior\n- [ ] Verify and document results\n");
        }
        var firstFeature = project.Features[0];
        Add(".specify/feature.json", JsonSerializer.Serialize(new { feature_directory = $"specs/001-{firstFeature.Id}" }));
        Add("docs/test-flows.md", "# Test flows\n\n" + string.Join("\n\n",
            Flatten(project.Features).SelectMany(f => f.Flows ?? []).Select(flow =>
                $"## {flow.Id} — {flow.Description}\n\nFeatures: {string.Join(", ", flow.FeatureIds)}\n\n" +
                string.Join("\n", flow.Steps.Select((step, i) => $"{i + 1}. {step}")) +
                $"\n\nExpected: {flow.Expected}")) + "\n");
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith("ProjectTemplate/", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            Add(resource["ProjectTemplate/".Length..], reader.ReadToEnd());
        }
        foreach (var name in new[] { "build_guides.py", "requirements.txt" })
        {
            using var stream = assembly.GetManifestResourceStream("GuideTemplate/" + name)!;
            using var reader = new StreamReader(stream);
            Add("guides/" + name, reader.ReadToEnd());
        }
        foreach (var lang in new[] { "en", "it" })
        {
            var heading = lang == "it" ? "Guida al software" : "Software guide";
            var screenshot = project.Platforms.Contains("react") ? "\n\n![Application home](../images/home.png)" : "";
            Add($"guides/raw/overview.{lang}.md", $"# {heading} — {project.Name}\n\n{project.Brief}{screenshot}\n\n" +
                string.Join("\n\n", Flatten(project.Features).Select(f => $"## {f.Name}\n\n{f.Description}")) + "\n");
        }
        Add("guides/languages.json", JsonSerializer.Serialize(new { defaultLanguage = language, available = new[] { "en", "it" } }));
        Add(".gitignore", ".env\n**/bin/\n**/obj/\n**/node_modules/\n**/dist/\n");
        var services = new List<string>();
        Add(".env.example", "API_PORT=8080\nWEB_PORT=5173\n");
        if (project.Platforms.Contains("dotnet"))
        {
            foreach (var layer in new[] { "Domains", "Business", "Infrastructures", "Applications" })
            {
                var sdk = layer == "Applications" ? "Microsoft.NET.Sdk.Web" : "Microsoft.NET.Sdk";
                var refs = layer switch
                {
                    "Business" => new[] { "Domains" },
                    "Infrastructures" => new[] { "Business" },
                    "Applications" => new[] { "Business", "Infrastructures" },
                    _ => Array.Empty<string>()
                };
                var references = string.Join("\n", refs.Select(r => $"    <ProjectReference Include=\"../{r}/{r}.csproj\" />"));
                Add($"src/backend/{layer}/{layer}.csproj", $"<Project Sdk=\"{sdk}\">\n  <PropertyGroup><TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>\n  <ItemGroup>\n{references}\n  </ItemGroup>\n</Project>\n");
            }
            Add("Rystem.Project.slnx", "<Solution>" + string.Concat(new[] { "Domains", "Business", "Infrastructures", "Applications" }
                .Select(layer => $"<Project Path=\"src/backend/{layer}/{layer}.csproj\" />")) +
                "<Project Path=\"tests/backend/Factory.Project.Tests.csproj\" /></Solution>\n");
            Add("global.json", "{ \"sdk\": { \"version\": \"11.0.101\", \"rollForward\": \"latestFeature\" } }\n");
            Add("tests/backend/Factory.Project.Tests.csproj", """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><IsTestProject>true</IsTestProject></PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
                    <PackageReference Include="xunit" Version="2.9.3" />
                    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.1"><PrivateAssets>all</PrivateAssets></PackageReference>
                    <ProjectReference Include="../../src/backend/Domains/Domains.csproj" />
                    <ProjectReference Include="../../src/backend/Business/Business.csproj" />
                  </ItemGroup>
                </Project>
                """);
            Add("src/backend/Applications/Program.cs", """
                var app = WebApplication.CreateBuilder(args).Build();
                app.MapGet("/health", () => Results.Ok(new { status = "ready" }));
                app.Run();
                """);
            Add("docker/api.Dockerfile", """
                FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
                WORKDIR /source
                COPY . .
                RUN dotnet publish src/backend/Applications/Applications.csproj -c Release -o /out
                FROM mcr.microsoft.com/dotnet/aspnet:11.0
                WORKDIR /app
                COPY --from=build /out .
                ENV ASPNETCORE_HTTP_PORTS=8080
                ENTRYPOINT ["dotnet", "Applications.dll"]
                """);
            services.Add("  api:\n    image: factory-project-api:local\n    build:\n      context: .\n      dockerfile: docker/api.Dockerfile\n    ports:\n      - \"${API_PORT:-8080}:8080\"");
        }
        if (project.Platforms.Contains("react"))
        {
            Add("src/frontend/package.json", """
                {"name":"generated-frontend","private":true,"type":"module","scripts":{"dev":"vite","build":"tsc --noEmit && vite build"},"dependencies":{"react":"19.1.0","react-dom":"19.1.0"},"devDependencies":{"@types/react":"19.1.2","@types/react-dom":"19.1.2","typescript":"5.8.3","vite":"6.4.6","tailwindcss":"4.3.5","@tailwindcss/vite":"4.3.5"}}
                """);
            Add("src/frontend/tsconfig.json", """
                {"compilerOptions":{"target":"ES2022","lib":["ES2022","DOM"],"module":"ESNext","moduleResolution":"bundler","jsx":"react-jsx","strict":true,"skipLibCheck":true},"include":["src"]}
                """);
            Add("src/frontend/vite.config.ts", """
                import { defineConfig } from 'vite';
                import tailwindcss from '@tailwindcss/vite';
                export default defineConfig({ plugins: [tailwindcss()], server: { proxy: { '/api': 'http://127.0.0.1:5080' } } });
                """);
            Add("src/frontend/components.json", """{"style":"new-york","rsc":false,"tsx":true,"tailwind":{"config":"","css":"src/styles.css","baseColor":"slate","cssVariables":true},"aliases":{"components":"@/components","ui":"@/components/ui","utils":"@/lib/utils"}}""");
            Add("src/frontend/src/styles.css", """
                @import "tailwindcss";
                :root { --background: #fff; --foreground: #20233a; --primary: #5146ce; }
                @theme inline { --color-background: var(--background); --color-foreground: var(--foreground); --color-primary: var(--primary); }
                """);
            Add("src/frontend/src/components/ui/button.tsx", """
                import type { ButtonHTMLAttributes } from 'react';
                export function Button({ className = '', ...props }: ButtonHTMLAttributes<HTMLButtonElement>) {
                  return <button className={'inline-flex items-center justify-center rounded-md bg-primary px-4 py-2 text-white ' + className} {...props} />;
                }
                """);
            Add("src/frontend/index.html", "<!doctype html><html><head><meta charset=\"utf-8\" /><title>Software</title></head><body><div id=\"root\"></div><script type=\"module\" src=\"/src/main.tsx\"></script></body></html>");
            Add("src/frontend/src/main.tsx", "import React from 'react';\nimport './styles.css';\nimport { createRoot } from 'react-dom/client';\ncreateRoot(document.getElementById('root')!).render(<h1>Not implemented</h1>);\n");
            Add("tests/frontend/package.json", """
                {"name":"generated-e2e","private":true,"type":"module","scripts":{"test":"playwright test","guides":"playwright test --config playwright.guides.config.ts"},"devDependencies":{"@playwright/test":"1.66.1"}}
                """);
            var backendServer = project.Platforms.Contains("dotnet") ? """
                { command: 'dotnet build ../../src/backend/Applications/Applications.csproj --no-restore -m:1 -nr:false && dotnet run --no-build --no-restore --no-launch-profile --project ../../src/backend/Applications/Applications.csproj --urls http://127.0.0.1:5080',
                  cwd: '.', url: 'http://127.0.0.1:5080/health', reuseExistingServer: false, timeout: 180000 },
                """ : "";
            Add("tests/frontend/playwright.config.ts", """
                import { defineConfig } from '@playwright/test';
                export default defineConfig({
                  testDir: '.',
                  testMatch: '**/*.spec.ts',
                  use: { baseURL: 'http://127.0.0.1:4173', browserName: 'chromium' },
                  webServer: [__BACKEND__
                    { command: 'npm --prefix ../../src/frontend run dev -- --host 127.0.0.1 --port 4173',
                      cwd: '.', url: 'http://127.0.0.1:4173', reuseExistingServer: false, timeout: 180000 }
                  ]
                });
                """.Replace("__BACKEND__", backendServer));
            Add("tests/frontend/playwright.guides.config.ts", """
                import { defineConfig } from '@playwright/test';
                import config from './playwright.config';
                export default defineConfig({ ...config, testMatch: '**/*.guide.ts' });
                """);
            Add("tests/frontend/home.guide.ts", """
                import { test } from '@playwright/test';
                import { mkdirSync } from 'node:fs';
                import { resolve } from 'node:path';
                test('capture application home', async ({ page }) => {
                  await page.goto('/');
                  const folder = resolve(process.cwd(), '../../guides/images');
                  mkdirSync(folder, { recursive: true });
                  await page.screenshot({ path: resolve(folder, 'home.png'), fullPage: true });
                });
                """);
            if (project.Platforms.Contains("dotnet"))
                Add("docker/nginx.conf", "server { listen 80; root /usr/share/nginx/html; location /api/ { proxy_pass http://api:8080; } location / { try_files $uri $uri/ /index.html; } }\n");
            Add("docker/web.Dockerfile", """
                FROM node:24-alpine AS build
                WORKDIR /source
                COPY src/frontend/ .
                RUN npm install --no-audit --no-fund && npm run build
                FROM nginx:alpine
                COPY --from=build /source/dist /usr/share/nginx/html
                """);
            if (project.Platforms.Contains("dotnet"))
            {
                var index = files.FindIndex(f => f.Path == "docker/web.Dockerfile");
                files[index] = files[index] with { Content = files[index].Content + "\nCOPY docker/nginx.conf /etc/nginx/conf.d/default.conf\n" };
            }
            services.Add("  web:\n    image: factory-project-web:local\n    build:\n      context: .\n      dockerfile: docker/web.Dockerfile\n    ports:\n      - \"${WEB_PORT:-5173}:80\"");
        }
        Add("compose.yaml", services.Count == 0 ? "services: {}\n" : "services:\n" + string.Join("\n", services) + "\n");
        var resources = new List<string>();
        foreach (var (enabled, name, port) in new[] {
            (project.Platforms.Contains("dotnet"), "api", 8080),
            (project.Platforms.Contains("react"), "web", 80) })
        {
            if (!enabled) continue;
            resources.Add(name + ".yaml");
            resources.Add(name + "-hpa.yaml");
            Add($"infra/kubernetes/{name}-hpa.yaml", $$"""
                apiVersion: autoscaling/v2
                kind: HorizontalPodAutoscaler
                metadata:
                  name: {{name}}
                spec:
                  scaleTargetRef:
                    apiVersion: apps/v1
                    kind: Deployment
                    name: {{name}}
                  minReplicas: 1
                  maxReplicas: 4
                  metrics:
                    - type: Resource
                      resource:
                        name: cpu
                        target: { type: Utilization, averageUtilization: 70 }
                """);
            Add($"infra/kubernetes/{name}.yaml", """
                apiVersion: v1
                kind: Service
                metadata:
                  name: __NAME__
                spec:
                  selector: { app: __NAME__ }
                  ports: [{ port: __PORT__, targetPort: __PORT__ }]
                ---
                apiVersion: apps/v1
                kind: Deployment
                metadata:
                  name: __NAME__
                spec:
                  replicas: 1
                  selector:
                    matchLabels: { app: __NAME__ }
                  template:
                    metadata:
                      labels: { app: __NAME__ }
                    spec:
                      containers:
                        - name: __NAME__
                          image: factory-project-__NAME__:local
                          ports: [{ containerPort: __PORT__ }]
                          resources:
                            requests: { cpu: 100m, memory: 128Mi }
                """.Replace("__NAME__", name).Replace("__PORT__", port.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        Add("infra/kubernetes/kustomization.yaml", "apiVersion: kustomize.config.k8s.io/v1beta1\nkind: Kustomization\nresources: " +
            (resources.Count == 0 ? "[]\n" : "\n" + string.Join("\n", resources.Select(r => "  - " + r)) + "\n"));
        Add("scripts/start.sh", """
            #!/usr/bin/env bash
            set -euo pipefail
            cd "$(dirname "$0")/.."
            [[ -f .env ]] || cp .env.example .env
            docker compose up --build -d
            """);
        Add("scripts/stop.sh", """
            #!/usr/bin/env bash
            set -euo pipefail
            cd "$(dirname "$0")/.."
            docker compose down
            """);
        Add("scripts/deploy-kubernetes.sh", """
            #!/usr/bin/env bash
            set -euo pipefail
            cd "$(dirname "$0")/.."
            : "${KUBE_CONTEXT:?Set the intended Kubernetes context}"
            [[ "$(kubectl config current-context)" == "$KUBE_CONTEXT" ]] || exit 1
            kubectl apply -k infra/kubernetes
            """);
        Add("scripts/guides.sh", """
            #!/usr/bin/env bash
            set -euo pipefail
            cd "$(dirname "$0")/.."
            if [[ -f tests/frontend/playwright.guides.config.ts ]]; then
              npm --prefix tests/frontend run guides
            fi
            python3 guides/build_guides.py --language "${1:-en}"
            """);
        Add("scripts/README.md", "# Operations\n\nCopy .env.example to .env and run scripts/start.sh. Build and publish images, update the Kubernetes image references, then run scripts/deploy-kubernetes.sh with KUBE_CONTEXT set.\n");
        foreach (var platform in project.Platforms.Where(p => p is "ios" or "android" or "unreal" or "blender"))
        {
            var prefix = $"NativeTemplate/{platform}/";
            foreach (var resource in assembly.GetManifestResourceNames())
            {
                var name = resource.Replace('\\', '/');
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                using var stream = assembly.GetManifestResourceStream(resource)!;
                using var reader = new StreamReader(stream);
                Add(name[prefix.Length..], reader.ReadToEnd());
            }
        }
        Add("docs/platform-tests.md", "# Platform tests\n\n.NET uses xUnit. Web uses Playwright. iOS uses XCTest and XCUITest. Android uses JUnit and instrumented Compose UI tests. Unreal uses Automation Framework and Gauntlet. Blender uses Python unittest in background mode.\n");
        Add("platforms.json", JsonSerializer.Serialize(project.Platforms));
        return [.. files];
    }
}
