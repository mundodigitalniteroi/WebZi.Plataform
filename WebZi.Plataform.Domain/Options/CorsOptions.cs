namespace WebZi.Plataform.Domain.Options
{
    public class CorsOptions
    {
        public const string SectionName = "Cors";
        public const string PolicyName = "WebZiCorsPolicy";

        public bool? Enable { get; set; }

        public string[] AllowedOrigins { get; set; }
    }
}
