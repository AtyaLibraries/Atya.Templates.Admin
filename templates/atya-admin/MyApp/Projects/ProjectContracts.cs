namespace MyApp.Projects;

internal static class ProjectLimits
{
    public const int Name = 200;
    public const int Description = 2000;
}

internal sealed record ProjectRow(Guid Id, string Name, string Status, DateOnly? DueDate);

internal sealed record ProjectDetails(
    Guid Id, string Name, string? Description, string Status, DateOnly? DueDate, DateTimeOffset CreatedAt);

/// <summary>The body of the create and edit forms. The nullable properties are the optional fields.</summary>
internal sealed record ProjectInput(string Name, string? Description, string Status, DateOnly? DueDate);

internal sealed record ProjectCreated(Guid Id);
