namespace org.company.external.TheCatApi;

public sealed class TheCatApiOptions
{
    public string BaseUrl { get; set; } = "https://api.thecatapi.com/v1/";
    public string ApiKey { get; set; } = string.Empty;
}