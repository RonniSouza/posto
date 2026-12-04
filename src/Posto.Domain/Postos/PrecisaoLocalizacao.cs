namespace Posto.Domain.Postos;

/// <summary>Quão confiável é a <see cref="Posto.Localizacao"/> de um posto.</summary>
public enum PrecisaoLocalizacao
{
    /// <summary>O geocodificador só achou a rua: o ponto pode estar longe do posto em vias longas.</summary>
    Rua = 1,

    /// <summary>O geocodificador achou o número do endereço.</summary>
    Numero = 2,

    /// <summary>Coordenada conferida por uma pessoa; tem prioridade sobre a geocodificação.</summary>
    Manual = 3,
}
