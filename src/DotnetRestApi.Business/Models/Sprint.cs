namespace org.company.business.Models;

public sealed record Sprint(int Id, string Name, DateOnly StartDate, DateOnly EndDate, string State, int ProjectId);
