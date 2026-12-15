using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Proyecto_Final.Controllers;
using Proyecto_Final.Models.Store;
using Proyecto_Final.Services;

namespace Proyecto_Final.Tests;

/// <summary>Agregar al carrito no saca al cliente de la página: sigue comprando y paga al final.</summary>
public sealed class FlujoCarritoTests
{
    [Fact]
    public void ElContadorSumaUnidadesYSeVaciaConElCarrito()
    {
        var session = new MemorySession();
        Assert.Equal(0, CartSession.CountUnits(session));

        CartSession.Save(session, [new CartItemViewModel { ProductoId = 1, Cantidad = 2 }, new CartItemViewModel { ProductoId = 2, Cantidad = 3 }]);
        Assert.Equal(5, CartSession.CountUnits(session));
        Assert.Equal(2, CartSession.Read(session).Count);

        session.Remove(CartSession.Key);
        Assert.Equal(0, CartSession.CountUnits(session));
    }

    [Theory]
    [InlineData("Index.cshtml", 1)]
    [InlineData("Shop.cshtml", 2)]
    [InlineData("Detail.cshtml", 1)]
    [InlineData("ComboDetail.cshtml", 1)]
    public void CadaBotonDeAgregarDejaAlClienteEnLaMismaPagina(string view, int forms)
    {
        var html = MobileCorreccionesTests.Read("Proyecto_Final", "Views", "Home", view);

        Assert.Equal(forms, Regex.Matches(html, @"<form asp-controller=""Cart"" asp-action=""Add").Count);
        Assert.Equal(forms, Regex.Matches(html, @"<form asp-controller=""Cart""[^>]* data-cart-add").Count);
        // Sin JavaScript, el servidor devuelve al cliente a la página donde estaba.
        Assert.Equal(forms, Regex.Matches(html, @"name=""returnUrl"" value=""@\(Context\.Request\.PathBase").Count);
    }

    [Fact]
    public void ElServidorNoMandaAlCarritoDespuesDeAgregarYSoloAceptaRutasPropias()
    {
        var cart = MobileCorreccionesTests.Read("Proyecto_Final", "Controllers", "CartController.cs");
        var add = cart[cart.IndexOf("IActionResult> Add(", StringComparison.Ordinal)..cart.IndexOf("IActionResult> Update(", StringComparison.Ordinal)];

        Assert.Equal(2, Regex.Matches(add, @"return ResultadoAgregar\(returnUrl\);").Count);
        Assert.Contains("Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl)", add, StringComparison.Ordinal);
    }

    [Fact]
    public void ElEncabezadoMuestraCuantosArticulosLleva()
    {
        var layout = MobileCorreccionesTests.Read("Proyecto_Final", "Views", "Shared", "_Layout.cshtml");

        // Uno en la barra y otro a la vista en celular, fuera del menú plegado.
        Assert.Equal(2, Regex.Matches(layout, @"data-cart-count ").Count);
        Assert.Contains("id=\"cartToast\"", layout, StringComparison.Ordinal);
        Assert.Contains("~/js/cart.js", layout, StringComparison.Ordinal);
        Assert.NotNull(typeof(CartController).GetMethod(nameof(CartController.Count))!.GetCustomAttributes(typeof(HttpGetAttribute), true).SingleOrDefault());
    }

    private sealed class MemorySession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = [];
        public bool IsAvailable => true;
        public string Id => "prueba";
        public IEnumerable<string> Keys => _values.Keys;
        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _values.Remove(key);
        public void Set(string key, byte[] value) => _values[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _values.TryGetValue(key, out value!);
    }
}
