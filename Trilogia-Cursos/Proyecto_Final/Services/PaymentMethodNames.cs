namespace Proyecto_Final.Services;

/// <summary>
/// Nombre que se muestra del método y del estado de pago de un pedido.
/// G3-19: los pedidos de Venta móvil contra entrega anteriores a la 0255 quedaron guardados como
/// «Crédito vendedor», que se confunde con un pedido a crédito.
/// Tienda en línea: el procedimiento de compra (0330) solo acepta los códigos con que nació el
/// checkout («SINPE Móvil simulado», «Tarjeta demo», «Transferencia simulada») y marca el pago como
/// «Confirmado simulado». El sistema ya está en producción, así que al cliente y al personal se les
/// muestran los nombres reales; los datos guardados no se cambian, solo cómo se muestran.
/// </summary>
public static class PaymentMethodNames
{
    public const string HistoricalSellerCashOnDelivery = "Crédito vendedor";

    // Códigos que guarda la base (no cambiar: los valida sp_Store_CreateOrderWithPromotions).
    public const string CashOnDelivery = "Efectivo contra entrega";
    public const string SinpeMovil = "SINPE Móvil simulado";
    public const string Card = "Tarjeta demo";
    public const string BankTransfer = "Transferencia simulada";
    public const string StoredOnlineStatus = "Confirmado simulado";

    /// <summary>Formas de pago de la tienda en línea, en el orden en que se ofrecen.</summary>
    public static readonly IReadOnlyList<PaymentOption> StoreOptions = new[]
    {
        new PaymentOption(CashOnDelivery, "Efectivo", "Paga al recibir o retirar el pedido."),
        new PaymentOption(SinpeMovil, "SINPE Móvil", "Le contactamos con el número al confirmar el pedido."),
        new PaymentOption(Card, "Tarjeta", "Con datáfono al recibir o retirar el pedido."),
        new PaymentOption(BankTransfer, "Transferencia bancaria", "Le contactamos con la cuenta al confirmar el pedido."),
    };

    public static string Display(string? metodoPago) => metodoPago?.Trim() switch
    {
        null or "" => "No registrado",
        HistoricalSellerCashOnDelivery => "Pago contra entrega",
        SinpeMovil => "SINPE Móvil",
        Card => "Tarjeta (datáfono)",
        BankTransfer => "Transferencia bancaria",
        _ => metodoPago!.Trim(),
    };

    /// <summary>Estado del pago tal como lo ve una persona: los pagos en línea se verifican o cobran al entregar.</summary>
    public static string DisplayStatus(string? estadoPago, string? metodoPago)
    {
        var estado = estadoPago?.Trim();
        if (string.IsNullOrEmpty(estado)) return "No registrado";
        if (!string.Equals(estado, StoredOnlineStatus, StringComparison.OrdinalIgnoreCase)) return estado;

        var metodo = metodoPago?.Trim();
        return metodo is SinpeMovil or BankTransfer
            ? "Pendiente de verificación"
            : "Se cobra al entregar";
    }

    public static bool IsStoreOption(string? metodoPago) =>
        StoreOptions.Any(option => string.Equals(option.Value, metodoPago?.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>Forma de pago de la tienda: código guardado, nombre visible y una ayuda corta.</summary>
public sealed record PaymentOption(string Value, string Label, string Help);
