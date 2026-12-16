using Atya.Admin;
using Atya.Admin.Audit;
using Atya.Admin.Authorization;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Projects;

internal static class ProjectEndpoints
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", ListAsync).RequirePermission(ProjectsModule.Read);
        group.MapGet("/{id:guid}", GetAsync).RequirePermission(ProjectsModule.Read);
        // Every write needs .Audited(...), or the app does not start.
        group.MapPost("/", CreateAsync).RequirePermission(ProjectsModule.Write).Audited("projects.create");
        group.MapPut("/{id:guid}", UpdateAsync).RequirePermission(ProjectsModule.Write).Audited("projects.update");
    }

    private static async Task<IResult> ListAsync(
        AdminListQuery list, ProjectsDbContext db, CancellationToken cancellationToken, string? status = null)
    {
        if (list.Validate("name", "status", "dueDate") is { } invalid)
        {
            return invalid;
        }

        IQueryable<Project> query = db.Projects.AsNoTracking();
        if (list.SearchPattern is { } pattern)
        {
            query = query.Where(p => EF.Functions.ILike(p.Name, pattern, AdminSearch.EscapeCharacter));
        }

        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(p => p.Status == status);
        }

        IOrderedQueryable<Project> ordered = list.Sort switch
        {
            "status" => list.Descending ? query.OrderByDescending(p => p.Status) : query.OrderBy(p => p.Status),
            "dueDate" => list.Descending ? query.OrderByDescending(p => p.DueDate) : query.OrderBy(p => p.DueDate),
            _ => list.Descending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name),
        };

        AdminPagedResult<Project> page = await ordered.ThenBy(p => p.Id).ToPagedResultAsync(list, cancellationToken);
        return Results.Ok(page.Map(p => new ProjectRow(p.Id, p.Name, p.Status, p.DueDate)));
    }

    private static async Task<IResult> GetAsync(Guid id, ProjectsDbContext db, CancellationToken cancellationToken) =>
        await db.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken) is { } p
            ? Results.Ok(new ProjectDetails(p.Id, p.Name, p.Description, p.Status, p.DueDate, p.CreatedAt))
            : Results.NotFound();

    private static async Task<IResult> CreateAsync(
        ProjectInput input, ProjectsDbContext db, IAdminAuditContext audit, CancellationToken cancellationToken)
    {
        if (Validate(input) is { } errors)
        {
            return Results.ValidationProblem(errors);
        }

        Project project = new() { Id = Guid.CreateVersion7(), CreatedAt = DateTimeOffset.UtcNow };
        Apply(project, input);
        db.Projects.Add(project);
        await db.SaveChangesAsync(cancellationToken);

        audit.Target("project", project.Id.ToString(), project.Name);
        return Results.Created($"/api/admin/projects/{project.Id}", new ProjectCreated(project.Id));
    }

    private static async Task<IResult> UpdateAsync(
        Guid id, ProjectInput input, ProjectsDbContext db, IAdminAuditContext audit, CancellationToken cancellationToken)
    {
        Project? project = await db.Projects.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (project is null)
        {
            return Results.NotFound();
        }

        audit.Target("project", project.Id.ToString(), project.Name);
        if (Validate(input) is { } errors)
        {
            return Results.ValidationProblem(errors);
        }

        if (project.Status != input.Status)
        {
            audit.Change("status", project.Status, input.Status);
        }

        Apply(project, input);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static void Apply(Project project, ProjectInput input)
    {
        project.Name = input.Name.Trim();
        project.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        project.Status = input.Status;
        project.DueDate = input.DueDate;
    }

    // The keys are the field names, so the form marks the field.
    private static Dictionary<string, string[]>? Validate(ProjectInput input)
    {
        Dictionary<string, string[]> errors = [];
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > ProjectLimits.Name)
        {
            errors["name"] = [$"Enter a name of at most {ProjectLimits.Name} characters."];
        }

        if (input.Description?.Trim().Length > ProjectLimits.Description)
        {
            errors["description"] = [$"Enter at most {ProjectLimits.Description} characters."];
        }

        if (!ProjectStatus.IsKnown(input.Status))
        {
            errors["status"] = ["Choose a status."];
        }

        return errors.Count == 0 ? null : errors;
    }
}
