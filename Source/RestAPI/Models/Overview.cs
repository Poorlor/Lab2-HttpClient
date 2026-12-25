namespace RestAPI.Models;

public record Table(string Name, string[] Headers, List<string[]> Rows, string Total = "");

public record ChartData(string Title, string Axis, string Unit, string[] Labels, double[] Values);

public record Overview(List<Employee> Employees, List<Contract> Contracts, List<Table> Reports,
    List<ChartData> Charts, int Forecast, string ForecastMonth, string[] Alerts);

public record Filter(DateOnly? From = null, DateOnly? To = null, string? Equipment = null, string? Country = null);
