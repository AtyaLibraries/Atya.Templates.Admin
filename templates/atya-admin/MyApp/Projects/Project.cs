namespace MyApp.Projects;

internal sealed class Project
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    public string Status { get; set; } = ProjectStatus.Planned;

    public DateOnly? DueDate { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>The stored values. Users see the labels declared in <see cref="ProjectPages"/>.</summary>
internal static class ProjectStatus
{
    public const string Planned = "planned";
    public const string Active = "active";
    public const string Done = "done";

    public static bool IsKnown(string? value) => value is Planned or Active or Done;
}
