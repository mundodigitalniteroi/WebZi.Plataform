namespace WebZi.Plataform.Domain.Options
{
    public record WSNfseOptions()
    {
        public bool Enable { get; init; }

        public bool IsDev { get; init; }

        public string DevUrl { get; init; }
    };
}
