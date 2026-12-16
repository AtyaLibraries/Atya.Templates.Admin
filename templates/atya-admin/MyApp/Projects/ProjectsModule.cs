using Atya.Admin;
using Atya.Admin.Authorization;
using Atya.Admin.Modules;

namespace MyApp.Projects;

/// <summary>
/// The sample module: one entity in its own schema, two permissions, a navigation item and four declared pages.
/// Copy it for your own module, or delete the folder and its line in Program.cs.
/// </summary>
internal sealed class ProjectsModule : IAdminModule
{
    internal const string Read = "projects.read";
    internal const string Write = "projects.write";

    public AdminModuleDescriptor Descriptor { get; } = new("projects", "Projects");

    public void ConfigureServices(IServiceCollection services) =>
        services.AddAdminModuleDatabase<ProjectsDbContext>(ProjectsDbContext.Schema);

    public void Contribute(IAdminContributions contributions)
    {
        contributions.Permission(new PermissionDefinition(Read, "View projects"));
        contributions.Permission(new PermissionDefinition(Write, "Create and edit projects"));

        contributions.Navigation(new NavigationItem("projects.list", "Projects", "/projects",
            Icon: "file-text", Group: "Work", Permission: Read));

        ProjectPages.Contribute(contributions);
    }

    // The group is /api/admin/projects.
    public void MapEndpoints(RouteGroupBuilder group) => ProjectEndpoints.Map(group);
}
