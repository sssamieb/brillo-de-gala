using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TiendaVestidos.Models;

namespace TiendaVestidos.Services;

// Comprobante del alquiler en PDF (con QuestPDF). Cada copia es una hoja: la del cliente y la que queda en la tienda.
// Lleva los vestidos con sus fechas y precios, el estado de cuenta, los pagos, las condiciones y las firmas.
public static class ComprobanteAlquiler
{
    public const string CopiaCliente = "cliente";
    public const string CopiaTienda = "tienda";

    private const string Marino = "#1f2b5c";      // el azul de la aplicación
    private const string MarinoSuave = "#e9ecf6";
    private const string Dorado = "#b8963e";
    private const string Gris = "#6b7280";

    // «cliente» o «tienda» da una sola copia; cualquier otro valor, las dos.
    public static string[] Copias(string? copia) => copia switch
    {
        CopiaCliente => [CopiaCliente],
        CopiaTienda => [CopiaTienda],
        _ => [CopiaCliente, CopiaTienda]
    };

    public static string NombreArchivo(int idAlquiler, string? copia) =>
        $"comprobante-alquiler-{idAlquiler}{(copia is CopiaCliente or CopiaTienda ? "-" + copia : "")}.pdf";

    public static byte[] Generar(Alquiler a, ResumenCuenta r, List<Pago> pagos, Reglas reglas, string[] copias) =>
        Crear(a, r, pagos, reglas, copias).GeneratePdf();

    public static IDocument Crear(Alquiler a, ResumenCuenta r, List<Pago> pagos, Reglas reglas, string[] copias)
    {
        var emitido = DateTime.Now;
        return Document.Create(doc =>
        {
            foreach (var copia in copias)
                doc.Page(hoja =>
                {
                    hoja.Size(PageSizes.Letter);
                    hoja.Margin(32);
                    hoja.DefaultTextStyle(t => t.FontSize(9.5f).FontColor("#1a1a1f"));
                    hoja.Header().Element(e => Encabezado(e, a, copia, emitido));
                    hoja.Content().PaddingVertical(10).Element(e => Contenido(e, a, r, pagos, reglas));
                    hoja.Footer().Element(e => Pie(e, a, copia));
                });
        })
        .WithMetadata(new DocumentMetadata { Title = $"Comprobante del alquiler N.º {a.IdAlquiler}", Author = "Brillo de Gala" });
    }

    private static void Encabezado(IContainer e, Alquiler a, string copia, DateTime emitido) => e.Column(col =>
    {
        col.Item().Row(fila =>
        {
            fila.RelativeItem().Column(c =>
            {
                c.Item().Text("Brillo de Gala").FontSize(22).Bold().FontColor(Marino);
                c.Item().Text("Alquiler de vestidos de fiesta, graduación y novia").FontColor(Gris);
            });
            fila.ConstantItem(190).Border(1.2f).BorderColor(Marino).Padding(6).Column(c =>
            {
                c.Item().AlignCenter().Text("COMPROBANTE DE ALQUILER").FontSize(9).Bold().FontColor(Marino);
                c.Item().AlignCenter().Text($"N.º {a.IdAlquiler:D6}").FontSize(17).Bold();
            });
        });
        col.Item().PaddingTop(8).Background(Marino).PaddingVertical(4).PaddingHorizontal(8).Row(fila =>
        {
            fila.RelativeItem().Text(copia == CopiaCliente ? "COPIA PARA EL CLIENTE" : "COPIA PARA LA TIENDA").Bold().FontColor(Colors.White);
            fila.AutoItem().Text($"Emitido el {emitido:dd/MM/yyyy HH:mm}").FontColor(Colors.White);
        });
    });

    private static void Contenido(IContainer e, Alquiler a, ResumenCuenta r, List<Pago> pagos, Reglas reglas) => e.Column(col =>
    {
        col.Spacing(12);

        // Datos del alquiler
        col.Item().Row(fila =>
        {
            fila.RelativeItem().Column(c =>
            {
                Dato(c, "Cliente", a.Cliente);
                Dato(c, "Carnet de identidad", string.IsNullOrWhiteSpace(a.CiCliente) ? "—" : a.CiCliente!);
            });
            fila.RelativeItem().Column(c =>
            {
                Dato(c, "Fecha de registro", a.FechaRegistro.Fecha());
                Dato(c, "Atendió", a.Empleado);
            });
            fila.RelativeItem().Column(c =>
            {
                Dato(c, "Estado", Estados.Texto(a.Estado));
                var validos = a.Detalles.Where(d => d.Estado != Estados.Detalle.Cancelado).ToList();
                if (validos.Count > 0)
                    Dato(c, "Retira desde / devuelve hasta",
                        $"{validos.Min(d => d.FechaInicio).AddDays(-1).Fecha()} / {validos.Max(d => d.FechaFin).Fecha()}");
            });
        });

        // Vestidos
        col.Item().Column(c =>
        {
            Titulo(c, $"Vestidos ({a.Detalles.Count})");
            c.Item().Table(t =>
            {
                t.ColumnsDefinition(d =>
                {
                    d.ConstantColumn(52);   // código
                    d.RelativeColumn();     // nombre
                    d.ConstantColumn(62);   // desde
                    d.ConstantColumn(62);   // hasta
                    d.ConstantColumn(30);   // días
                    d.ConstantColumn(58);   // precio
                    d.ConstantColumn(48);   // descuento
                    d.ConstantColumn(60);   // subtotal
                    d.ConstantColumn(58);   // garantía
                });
                t.Header(h =>
                {
                    foreach (var (texto, derecha) in new[] { ("Código", false), ("Vestido", false), ("Desde", false), ("Hasta", false),
                                 ("Días", true), ("Precio", true), ("Desc.", true), ("Subtotal", true), ("Garantía", true) })
                    {
                        var celda = h.Cell().Background(MarinoSuave).Padding(4);
                        (derecha ? celda.AlignRight() : celda).Text(texto).Bold().FontColor(Marino);
                    }
                });
                foreach (var d in a.Detalles)
                {
                    var cancelado = d.Estado == Estados.Detalle.Cancelado;
                    var color = cancelado ? Gris : "#1a1a1f";
                    Celda(t).Text(d.CodigoVestido).FontColor(color);
                    Celda(t).Text(cancelado ? $"{d.NombreVestido} (cancelado)" : d.NombreVestido).FontColor(color);
                    Celda(t).Text(d.FechaInicio.Fecha()).FontColor(color);
                    Celda(t).Text(d.FechaFin.Fecha()).FontColor(color);
                    Celda(t).AlignRight().Text(d.Dias.ToString()).FontColor(color);
                    Celda(t).AlignRight().Text(d.PrecioAlquiler.Numero()).FontColor(color);
                    Celda(t).AlignRight().Text(d.Descuento > 0 ? "− " + d.Descuento.Numero() : "—").FontColor(color);
                    Celda(t).AlignRight().Text(d.Subtotal.Numero()).SemiBold().FontColor(color);
                    Celda(t).AlignRight().Text(d.Garantia.Numero()).FontColor(color);
                }
            });
            c.Item().PaddingTop(3).Text("Montos en bolivianos (Bs). Los vestidos cancelados no se suman.").FontSize(8).FontColor(Gris);
        });

        // Estado de cuenta y pagos, lado a lado
        col.Item().Row(fila =>
        {
            fila.RelativeItem(3).PaddingRight(14).Column(c =>
            {
                Titulo(c, $"Pagos ({pagos.Count})");
                if (pagos.Count == 0)
                {
                    c.Item().PaddingTop(4).Text("Todavía no hay pagos.").FontColor(Gris);
                    return;
                }
                c.Item().Table(t =>
                {
                    t.ColumnsDefinition(d =>
                    {
                        d.ConstantColumn(92);
                        d.RelativeColumn(3);
                        d.RelativeColumn(2);
                        d.ConstantColumn(66);
                    });
                    t.Header(h =>
                    {
                        h.Cell().Background(MarinoSuave).Padding(4).Text("Fecha").Bold().FontColor(Marino);
                        h.Cell().Background(MarinoSuave).Padding(4).Text("Concepto").Bold().FontColor(Marino);
                        h.Cell().Background(MarinoSuave).Padding(4).Text("Método").Bold().FontColor(Marino);
                        h.Cell().Background(MarinoSuave).Padding(4).AlignRight().Text("Monto").Bold().FontColor(Marino);
                    });
                    foreach (var p in pagos)
                    {
                        var salida = Estados.Pago.EsSalida(p.Concepto);
                        Celda(t).Text(p.FechaPago.Fecha());
                        Celda(t).Text(string.IsNullOrWhiteSpace(p.Referencia) ? Estados.Texto(p.Concepto) : $"{Estados.Texto(p.Concepto)} · {p.Referencia}");
                        Celda(t).Text(Estados.Texto(p.MetodoPago));
                        Celda(t).AlignRight().Text((salida ? "− " : "") + p.Monto.Numero()).FontColor(salida ? "#b42318" : "#1a1a1f");
                    }
                });
            });

            fila.RelativeItem(2).Column(c =>
            {
                Titulo(c, "Estado de cuenta");
                c.Item().PaddingTop(2).Column(s =>
                {
                    Suma(s, "Total del alquiler", r.TotalAlquiler.Bs());
                    Suma(s, "Pagado (anticipo + alquiler)", r.PagadoAlquiler.Bs());
                    Suma(s, "Saldo del alquiler", r.SaldoAlquiler.Bs(), fuerte: true, linea: true);
                    Suma(s, "Garantía exigida", r.GarantiaExigida.Bs(), linea: true);
                    Suma(s, "Garantía en caja", r.GarantiaEnCaja.Bs());
                    if (r.MultasTotal > 0)
                    {
                        Suma(s, "Multas", r.MultasTotal.Bs(), linea: true);
                        Suma(s, "Multas pendientes", r.MultasPendientes.Bs());
                    }
                    s.Item().PaddingTop(5).Background(r.Deuda > 0 ? "#fdecea" : "#e8f5ec").Padding(5).Row(x =>
                    {
                        x.RelativeItem().Text(r.Deuda > 0 ? "Falta pagar" : "Sin deuda").Bold();
                        x.AutoItem().Text(r.Deuda.Bs()).Bold();
                    });
                });
            });
        });

        if (!string.IsNullOrWhiteSpace(a.Observaciones))
            col.Item().Column(c =>
            {
                Titulo(c, "Observaciones");
                c.Item().PaddingTop(3).Text(a.Observaciones);
            });

        // Condiciones
        col.Item().Column(c =>
        {
            Titulo(c, "Condiciones");
            foreach (var regla in new[]
            {
                "El vestido se retira desde el día anterior a la fecha de inicio, con el alquiler pagado y la garantía.",
                $"Se devuelve hasta la fecha «hasta». Cada día de atraso tiene una multa de {reglas.MultaPorDia.Bs()}; los daños también se cobran como multa.",
                "La garantía se devuelve cuando vuelve el vestido; si quedan multas o saldo por pagar, se puede usar para cubrirlos.",
                "Presente este comprobante y su carnet al retirar y al devolver el vestido."
            })
                c.Item().PaddingTop(2).Row(x =>
                {
                    x.ConstantItem(10).Text("•").FontColor(Dorado);
                    x.RelativeItem().Text(regla).FontSize(8.5f).FontColor("#374151");
                });
        });

        // Firmas
        col.Item().PaddingTop(34).Row(fila =>
        {
            Firma(fila.RelativeItem(), "Firma del cliente", $"{a.Cliente}{(string.IsNullOrWhiteSpace(a.CiCliente) ? "" : " · CI " + a.CiCliente)}");
            fila.ConstantItem(60);
            Firma(fila.RelativeItem(), "Firma y sello de la tienda", $"Atendió: {a.Empleado}");
        });
        col.Item().AlignCenter().Text("Con su firma, el cliente acepta las condiciones de este alquiler.").FontSize(8).FontColor(Gris);
    });

    private static void Pie(IContainer e, Alquiler a, string copia) => e.BorderTop(0.6f).BorderColor("#d1d5db").PaddingTop(4).Row(fila =>
    {
        fila.RelativeItem().Text($"Brillo de Gala · Alquiler N.º {a.IdAlquiler} · {(copia == CopiaCliente ? "Copia del cliente" : "Copia de la tienda")}")
            .FontSize(8).FontColor(Gris);
        fila.AutoItem().Text(t =>
        {
            t.DefaultTextStyle(s => s.FontSize(8).FontColor(Gris));
            t.Span("Hoja ");
            t.CurrentPageNumber();
            t.Span(" de ");
            t.TotalPages();
        });
    });

    private static void Dato(ColumnDescriptor c, string etiqueta, string valor)
    {
        c.Item().Text(etiqueta).FontSize(8).FontColor(Gris);
        c.Item().PaddingBottom(5).Text(valor).SemiBold();
    }

    private static void Titulo(ColumnDescriptor c, string texto) =>
        c.Item().BorderBottom(1).BorderColor(Dorado).PaddingBottom(2).Text(texto).FontSize(11).Bold().FontColor(Marino);

    private static IContainer Celda(TableDescriptor t) =>
        t.Cell().BorderBottom(0.5f).BorderColor("#e5e7eb").PaddingVertical(4).PaddingHorizontal(4);

    private static void Suma(ColumnDescriptor c, string texto, string monto, bool fuerte = false, bool linea = false)
    {
        var item = linea ? c.Item().PaddingTop(3).BorderTop(0.5f).BorderColor("#e5e7eb").PaddingTop(3) : c.Item().PaddingVertical(1);
        item.Row(x =>
        {
            var t = x.RelativeItem().Text(texto);
            var m = x.AutoItem().Text(monto);
            if (fuerte) { t.Bold(); m.Bold(); }
        });
    }

    private static void Firma(IContainer e, string titulo, string detalle) => e.Column(c =>
    {
        c.Item().BorderTop(0.8f).BorderColor("#1a1a1f").PaddingTop(3).AlignCenter().Text(titulo).SemiBold();
        c.Item().AlignCenter().Text(detalle).FontSize(8).FontColor(Gris);
    });
}
