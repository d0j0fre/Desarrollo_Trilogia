using System.Text.Json;
using Proyecto_Final.Models.Store;

namespace Proyecto_Final.Services
{
    /// <summary>Carrito guardado en la sesión: lo comparten el controlador y el contador del encabezado.</summary>
    public static class CartSession
    {
        public const string Key = "CartItems";

        public static List<CartItemViewModel> Read(ISession session)
        {
            var json = session.GetString(Key);
            return string.IsNullOrWhiteSpace(json)
                ? new List<CartItemViewModel>()
                : JsonSerializer.Deserialize<List<CartItemViewModel>>(json) ?? new List<CartItemViewModel>();
        }

        public static void Save(ISession session, List<CartItemViewModel> items) =>
            session.SetString(Key, JsonSerializer.Serialize(items));

        /// <summary>Unidades en el carrito (dos cervezas y un vino son 3).</summary>
        public static int CountUnits(ISession session) => Read(session).Sum(item => Math.Max(item.Cantidad, 0));
    }
}
