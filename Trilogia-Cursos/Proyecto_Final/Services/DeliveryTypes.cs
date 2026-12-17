namespace Proyecto_Final.Services;

/// <summary>
/// Tipos de entrega de la tienda en línea. Usan los mismos textos que ya guarda Venta móvil, para que el
/// tablero de entregas (0324: solo «Envío a domicilio» y «Entrega a domicilio») no liste los retiros.
/// </summary>
public static class DeliveryTypes
{
    public const string HomeDelivery = "Envío a domicilio";
    public const string StorePickup = "Retiro en local";
    public const string StorePickupAddress = "Retiro en local - Supermercado Mayoreo, San José, Costa Rica";

    public static readonly IReadOnlyList<string> Store = new[] { HomeDelivery, StorePickup };

    /// <summary>Devuelve el tipo de entrega válido de la tienda; cualquier otro valor vuelve a envío a domicilio.</summary>
    public static string Normalize(string? tipoEntrega) =>
        string.Equals(tipoEntrega?.Trim(), StorePickup, StringComparison.OrdinalIgnoreCase) ? StorePickup : HomeDelivery;

    public static bool IsPickup(string? tipoEntrega) =>
        string.Equals(tipoEntrega?.Trim(), StorePickup, StringComparison.OrdinalIgnoreCase);
}
