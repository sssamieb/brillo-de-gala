using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TiendaVestidos.Models;

namespace TiendaVestidos.Services;

// Comprobante del alquiler en PDF (con QuestPDF). Cada copia es una hoja aparte, con su propia numeración:
// la del cliente y la que queda en la tienda. Lleva las fechas de retiro y devolución, los vestidos,
// los pagos, el estado de cuenta, las condiciones y las firmas (al pie de la hoja).
public static class ComprobanteAlquiler
{
    public const string CopiaCliente = "cliente";
    public const string CopiaTienda = "tienda";
    public static readonly string[] AmbasCopias = [CopiaCliente, CopiaTienda];

    // Colores de la aplicación (tema noche: marino y dorado).
    private const string Marino = "#1f2b5c";
    private const string Panel = "#f4f6fb";
    private const string Linea = "#e3e6ee";
    private const string Dorado = "#b8963e";
    private const string DoradoSuave = "#f6edd3";
    private const string Tinta = "#1a1a1f";
    private const string Gris = "#6b7280";
    private const string Rojo = "#b42318";
    private const string RojoSuave = "#fdecea";
    private const string Verde = "#1e6b3a";
    private const string VerdeSuave = "#e8f5ec";

    // El logo va dentro del programa (recurso incrustado), así funciona igual en Visual Studio y publicado.
    private static readonly Lazy<string?> Logo = new(() =>
    {
        using var s = typeof(ComprobanteAlquiler).Assembly.GetManifestResourceStream("logo.svg");
        return s is null ? null : new StreamReader(s).ReadToEnd();
    });

    public static string NombreArchivo(int idAlquiler, string? copia) =>
        $"comprobante-alquiler-{idAlquiler}{(copia is CopiaCliente or CopiaTienda ? "-" + copia : "")}.pdf";

    public static byte[] Generar(Alquiler a, ResumenCuenta r, List<Pago> pagos, Reglas reglas, string[] copias)
    {
        var emitido = DateTime.Now;
        var hojas = copias.Select(c => Copia(a, r, pagos, reglas, c, emitido)).ToArray();
        // Cada copia numera sus hojas por separado («Hoja 1 de 1»): la del cliente se entrega sola.
        return hojas.Length == 1 ? hojas[0].GeneratePdf() : Document.Merge(hojas).UseOriginalPageNumbers().GeneratePdf();
    }

    private static Document Copia(Alquiler a, ResumenCuenta r, List<Pago> pagos, Reglas reglas, string copia, DateTime emitido) =>
        Document.Create(doc => doc.Page(hoja =>
        {
            hoja.Size(PageSizes.Letter);
            hoja.MarginHorizontal(40);
            hoja.MarginVertical(34);
            hoja.DefaultTextStyle(t => t.FontSize(9.5f).FontColor(Tinta).LineHeight(1.25f));
            hoja.Header().Element(e => Encabezado(e, a, copia));
            hoja.Content().PaddingVertical(12).Element(e => Contenido(e, a, r, pagos, reglas));
            hoja.Footer().Element(e => Pie(e, a, copia, emitido));
        }))
        .WithMetadata(new DocumentMetadata { Title = $"Comprobante del alquiler N.º {a.IdAlquiler}", Author = "Brillo de Gala" });

    // ---------- Encabezado: marca a la izquierda, número y copia a la derecha ----------

    private static void Encabezado(IContainer e, Alquiler a, string copia) => e.Column(col =>
    {
        col.Item().Row(fila =>
        {
            if (Logo.Value is { } svg)
                fila.ConstantItem(44).Height(44).Svg(svg);
            fila.RelativeItem().PaddingLeft(Logo.Value is null ? 0 : 10).AlignMiddle().Column(c =>
            {
                c.Item().Text("Brillo de Gala").FontSize(20).Bold().FontColor(Marino);
                c.Item().Text("Alquiler de vestidos de fiesta, graduación y novia").FontSize(8.5f).FontColor(Gris);
            });
            fila.AutoItem().AlignMiddle().AlignRight().Column(c =>
            {
                c.Item().AlignRight().Text("Comprobante de alquiler").FontSize(8.5f).FontColor(Gris);
                c.Item().AlignRight().Text($"N.º {a.IdAlquiler:D6}").FontSize(17).Bold().FontColor(Marino);
                c.Item().AlignRight().PaddingTop(3).Background(DoradoSuave).CornerRadius(8).PaddingHorizontal(8).PaddingVertical(2)
                    .Text(copia == CopiaCliente ? "Copia del cliente" : "Copia de la tienda").FontSize(8).SemiBold().FontColor(Marino);
            });
        });
        col.Item().PaddingTop(10).LineHorizontal(1.5f).LineColor(Dorado);
    });

    // ---------- Contenido ----------

    private static void Contenido(IContainer e, Alquiler a, ResumenCuenta r, List<Pago> pagos, Reglas reglas) => e.Column(col =>
    {
        col.Spacing(13);
        col.Item().Element(x => Datos(x, a));
        col.Item().Element(x => Vestidos(x, a, r));
        col.Item().Row(fila =>
        {
            fila.RelativeItem(3).PaddingRight(16).Element(x => Pagos(x, pagos));
            fila.RelativeItem(2).Element(x => Cuenta(x, r));
        });
        if (!string.IsNullOrWhiteSpace(a.Observaciones))
            col.Item().Column(c =>
            {
                Titulo(c, "Observaciones");
                c.Item().PaddingTop(4).Text(a.Observaciones);
            });
        col.Item().Element(x => Condiciones(x, reglas));
    });

    // Quién, quién atendió y, bien visibles, cuándo se retira y hasta cuándo se devuelve.
    private static void Datos(IContainer e, Alquiler a)
    {
        var validos = a.Detalles.Where(d => d.Estado != Estados.Detalle.Cancelado).ToList();
        DateOnly? retira = validos.Count > 0 ? validos.Min(d => d.FechaInicio).AddDays(-1) : null;
        DateOnly? devuelve = validos.Count > 0 ? validos.Max(d => d.FechaFin) : null;

        e.Background(Panel).CornerRadius(6).Padding(12).Row(fila =>
        {
            fila.RelativeItem(5).Column(c =>
            {
                Etiqueta(c, "Cliente");
                c.Item().Text(a.Cliente).FontSize(10.5f).SemiBold();
                if (!string.IsNullOrWhiteSpace(a.CiCliente)) c.Item().Text($"CI {a.CiCliente}").FontColor(Gris);
            });
            fila.RelativeItem(5).PaddingLeft(10).Column(c =>
            {
                Etiqueta(c, "Atendió");
                c.Item().Text(a.Empleado).FontSize(10.5f).SemiBold();
                c.Item().Text($"Registrado el {DateOnly.FromDateTime(a.FechaRegistro).Fecha()}").FontColor(Gris);
                c.Item().Text($"Estado: {Estados.Texto(a.Estado)}").FontColor(Gris);
            });
            fila.RelativeItem(4).PaddingLeft(10).BorderLeft(1).BorderColor(Linea).PaddingLeft(12).Column(c =>
            {
                Etiqueta(c, "Retira desde");
                c.Item().Text(retira.Fecha()).FontSize(13).Bold().FontColor(Marino);
            });
            fila.RelativeItem(4).PaddingLeft(10).Column(c =>
            {
                Etiqueta(c, "Devuelve hasta");
                c.Item().Text(devuelve.Fecha()).FontSize(13).Bold().FontColor(Marino);
            });
        });
    }

    private static void Vestidos(IContainer e, Alquiler a, ResumenCuenta r) => e.Column(c =>
    {
        Titulo(c, a.Detalles.Count == 1 ? "Vestido" : $"Vestidos ({a.Detalles.Count})");
        c.Item().PaddingTop(4).Table(t =>
        {
            t.ColumnsDefinition(d =>
            {
                d.RelativeColumn();     // vestido (con su código)
                d.ConstantColumn(64);   // desde
                d.ConstantColumn(64);   // hasta
                d.ConstantColumn(32);   // días
                d.ConstantColumn(56);   // por día
                d.ConstantColumn(50);   // descuento
                d.ConstantColumn(62);   // subtotal
                d.ConstantColumn(58);   // garantía
            });
            t.Header(h =>
            {
                foreach (var (texto, derecha) in new[] { ("Vestido", false), ("Desde", false), ("Hasta", false), ("Días", true),
                             ("Por día", true), ("Desc.", true), ("Subtotal", true), ("Garantía", true) })
                {
                    var celda = h.Cell().BorderBottom(1).BorderColor(Marino).PaddingVertical(4).PaddingHorizontal(4);
                    (derecha ? celda.AlignRight() : celda).Text(texto).FontSize(8.5f).SemiBold().FontColor(Marino);
                }
            });

            var n = 0;
            foreach (var d in a.Detalles)
            {
                var cancelado = d.Estado == Estados.Detalle.Cancelado;
                var color = cancelado ? Gris : Tinta;
                var fondo = n++ % 2 == 1 ? Panel : "#ffffff";
                Celda(t, fondo).Column(x =>
                {
                    x.Item().Text(d.NombreVestido).SemiBold().FontColor(color);
                    x.Item().Text(cancelado ? $"{d.CodigoVestido} · cancelado, no se cobra" : d.CodigoVestido).FontSize(8).FontColor(Gris);
                });
                Celda(t, fondo).AlignMiddle().Text(d.FechaInicio.Fecha()).FontColor(color);
                Celda(t, fondo).AlignMiddle().Text(d.FechaFin.Fecha()).FontColor(color);
                Celda(t, fondo).AlignMiddle().AlignRight().Text(d.Dias.ToString()).FontColor(color);
                Celda(t, fondo).AlignMiddle().AlignRight().Text(d.PrecioPorDia.Numero()).FontColor(color);
                Celda(t, fondo).AlignMiddle().AlignRight().Text(d.Descuento > 0 ? "− " + d.Descuento.Numero() : "—").FontColor(color);
                Celda(t, fondo).AlignMiddle().AlignRight().Text(d.Subtotal.Numero()).SemiBold().FontColor(color);
                Celda(t, fondo).AlignMiddle().AlignRight().Text(d.Garantia.Numero()).FontColor(color);
            }

            // Totales (sin los vestidos cancelados)
            t.Cell().ColumnSpan(6).BorderTop(1).BorderColor(Marino).PaddingVertical(5).PaddingHorizontal(4).AlignRight()
                .Text("Total").SemiBold();
            t.Cell().BorderTop(1).BorderColor(Marino).PaddingVertical(5).PaddingHorizontal(4).AlignRight()
                .Text(r.TotalAlquiler.Numero()).Bold().FontColor(Marino);
            t.Cell().BorderTop(1).BorderColor(Marino).PaddingVertical(5).PaddingHorizontal(4).AlignRight()
                .Text(r.GarantiaExigida.Numero()).Bold().FontColor(Marino);
        });
        c.Item().PaddingTop(3).Text("Montos en bolivianos (Bs).").FontSize(8).FontColor(Gris);
    });

    private static void Pagos(IContainer e, List<Pago> pagos) => e.Column(c =>
    {
        Titulo(c, "Pagos");
        if (pagos.Count == 0)
        {
            c.Item().PaddingTop(6).Text("Todavía no hay pagos registrados.").FontColor(Gris);
            return;
        }
        c.Item().PaddingTop(4).Table(t =>
        {
            t.ColumnsDefinition(d =>
            {
                d.ConstantColumn(56);   // fecha
                d.RelativeColumn();     // concepto
                d.ConstantColumn(66);   // método
                d.ConstantColumn(54);   // monto
            });
            foreach (var p in pagos)
            {
                var salida = Estados.Pago.EsSalida(p.Concepto);
                FilaPago(t).Text(DateOnly.FromDateTime(p.FechaPago).Fecha()).FontColor(Gris);
                FilaPago(t).Text(string.IsNullOrWhiteSpace(p.Referencia) ? Estados.Texto(p.Concepto) : $"{Estados.Texto(p.Concepto)} · {p.Referencia}");
                FilaPago(t).Text(Estados.Texto(p.MetodoPago)).FontColor(Gris);
                FilaPago(t).AlignRight().Text((salida ? "− " : "") + p.Monto.Numero()).FontColor(salida ? Rojo : Tinta);
            }
        });
    });

    // Estado de cuenta: lo importante es «Falta pagar», en grande.
    private static void Cuenta(IContainer e, ResumenCuenta r) => e.Column(c =>
    {
        Titulo(c, "Estado de cuenta");
        c.Item().PaddingTop(4).Column(s =>
        {
            Suma(s, "Total del alquiler", r.TotalAlquiler.Bs());
            Suma(s, "Pagado", r.PagadoAlquiler.Bs());
            Suma(s, "Garantía cobrada", $"{r.GarantiaEnCaja.Bs()} de {r.GarantiaExigida.Bs()}");
            if (r.MultasTotal > 0) Suma(s, "Multas por pagar", $"{r.MultasPendientes.Bs()} de {r.MultasTotal.Bs()}");
        });
        var debe = r.Deuda > 0;
        c.Item().PaddingTop(8).Background(debe ? RojoSuave : VerdeSuave).CornerRadius(6).PaddingVertical(8).PaddingHorizontal(10).Row(x =>
        {
            x.RelativeItem().AlignMiddle().Text(debe ? "Falta pagar" : "Todo pagado").SemiBold().FontColor(debe ? Rojo : Verde);
            x.AutoItem().Text(r.Deuda.Bs()).FontSize(14).Bold().FontColor(debe ? Rojo : Verde);
        });
    });

    private static void Condiciones(IContainer e, Reglas reglas) => e.ShowEntire().Column(c =>
    {
        Titulo(c, "Condiciones");
        foreach (var regla in new[]
        {
            "El vestido se retira desde el día anterior a la fecha de inicio, con el alquiler pagado y la garantía.",
            $"Se devuelve hasta la fecha indicada. Cada día de atraso tiene una multa de {reglas.MultaPorDia.Bs()}; los daños también se cobran como multa.",
            "La garantía se devuelve cuando vuelve el vestido; si quedan multas o saldo por pagar, se usa para cubrirlos. Presente este comprobante y su carnet al retirar y al devolver el vestido."
        })
            c.Item().PaddingTop(2).Row(x =>
            {
                x.ConstantItem(10).Text("•").FontColor(Dorado);
                x.RelativeItem().Text(regla).FontSize(8).FontColor("#374151");
            });
    });

    // ---------- Pie: firmas al final de la hoja y la línea con la copia y la numeración ----------

    private static void Pie(IContainer e, Alquiler a, string copia, DateTime emitido) => e.Column(col =>
    {
        col.Item().PaddingTop(6).Row(fila =>
        {
            Firma(fila.RelativeItem(), "Firma del cliente", $"{a.Cliente}{(string.IsNullOrWhiteSpace(a.CiCliente) ? "" : " · CI " + a.CiCliente)}");
            fila.ConstantItem(60);
            Firma(fila.RelativeItem(), "Firma y sello de la tienda", $"Atendió: {a.Empleado}");
        });
        col.Item().PaddingTop(6).AlignCenter().Text("Con su firma, el cliente acepta las condiciones de este alquiler.").FontSize(8).FontColor(Gris);
        col.Item().PaddingTop(10).BorderTop(0.6f).BorderColor(Linea).PaddingTop(5).Row(fila =>
        {
            fila.RelativeItem().Text($"Brillo de Gala · Alquiler N.º {a.IdAlquiler} · {(copia == CopiaCliente ? "Copia del cliente" : "Copia de la tienda")} · Emitido el {emitido.Fecha()}")
                .FontSize(7.5f).FontColor(Gris);
            fila.AutoItem().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(7.5f).FontColor(Gris));
                t.Span("Hoja ");
                t.CurrentPageNumber();
                t.Span(" de ");
                t.TotalPages();
            });
        });
    });

    // ---------- Piezas ----------

    private static void Etiqueta(ColumnDescriptor c, string texto) =>
        c.Item().PaddingBottom(2).Text(texto).FontSize(8).FontColor(Gris);

    private static void Titulo(ColumnDescriptor c, string texto) =>
        c.Item().Text(texto).FontSize(11).Bold().FontColor(Marino);

    private static IContainer Celda(TableDescriptor t, string fondo) =>
        t.Cell().Background(fondo).PaddingVertical(5).PaddingHorizontal(4);

    private static IContainer FilaPago(TableDescriptor t) =>
        t.Cell().BorderBottom(0.5f).BorderColor(Linea).PaddingVertical(3).PaddingHorizontal(3).DefaultTextStyle(x => x.FontSize(8.5f));

    private static void Suma(ColumnDescriptor c, string texto, string monto) =>
        c.Item().BorderBottom(0.5f).BorderColor(Linea).PaddingVertical(4).Row(x =>
        {
            x.RelativeItem().Text(texto).FontColor(Gris);
            x.AutoItem().Text(monto).SemiBold();
        });

    private static void Firma(IContainer e, string titulo, string detalle) => e.Column(c =>
    {
        c.Item().Height(24);
        c.Item().BorderTop(0.8f).BorderColor(Tinta).PaddingTop(3).AlignCenter().Text(titulo).SemiBold();
        c.Item().AlignCenter().Text(detalle).FontSize(8).FontColor(Gris);
    });
}
