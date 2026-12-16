using Atya.Admin.Modules;

namespace MyApp.Projects;

/// <summary>The pages; the admin UI draws them, so there is no frontend code.</summary>
internal static class ProjectPages
{
    private static readonly IReadOnlyList<Choice> Statuses = Choices.Of(
        (ProjectStatus.Planned, "Planned"), (ProjectStatus.Active, "Active"), (ProjectStatus.Done, "Done"));

    public static void Contribute(IAdminContributions contributions)
    {
        ValueFormat status = ValueFormat.Badge(
            (ProjectStatus.Planned, "Planned", Tone.Neutral),
            (ProjectStatus.Active, "Active", Tone.Info),
            (ProjectStatus.Done, "Done", Tone.Success));

        contributions.Page(AdminPage.List<ProjectRow>("projects.list", "/projects", "Projects", ProjectsModule.Read)
            .From("/")
            .Column(p => p.Name, "Name")
            .Column(p => p.Status, "Status", status)
            .Column(p => p.DueDate, "Due")
            .Search("Search projects")
            .Filter(p => p.Status, "Status", Statuses)
            .DefaultSort(p => p.Name)
            .RowLink("/projects/{id}")
            .Create("New project", "/projects/new", ProjectsModule.Write));

        contributions.Page(AdminPage.Detail<ProjectDetails>("projects.detail", "/projects/{id}", "{name}", ProjectsModule.Read)
            .From("/{id}")
            .Field(p => p.Status, "Status", status)
            .Field(p => p.Description, "Description")
            .Field(p => p.DueDate, "Due")
            .Field(p => p.CreatedAt, "Created", ValueFormat.DateTime())
            .Edit("/projects/{id}/edit", ProjectsModule.Write));

        contributions.Page(AdminPage.Form<ProjectInput>("projects.new", "/projects/new", "New project", ProjectsModule.Write)
            .Submit(HttpMethod.Post, "/")
            .Field(p => p.Name, "Name", maxLength: ProjectLimits.Name)
            .Field(p => p.Description, "Description", maxLength: ProjectLimits.Description, multiline: true)
            .Field(p => p.Status, "Status", options: Statuses, defaultValue: ProjectStatus.Planned)
            .Field(p => p.DueDate, "Due")
            .AfterSave("/projects/{id}"));

        contributions.Page(AdminPage.Form<ProjectInput>("projects.edit", "/projects/{id}/edit", "Edit project", ProjectsModule.Write)
            .Load("/{id}")
            .Submit(HttpMethod.Put, "/{id}")
            .Field(p => p.Name, "Name", maxLength: ProjectLimits.Name)
            .Field(p => p.Description, "Description", maxLength: ProjectLimits.Description, multiline: true)
            .Field(p => p.Status, "Status", options: Statuses)
            .Field(p => p.DueDate, "Due")
            .AfterSave("/projects/{id}"));
    }
}
