using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SetupHub.Janela.Kit;

static class Helice
{
    // Raio 100 e centro na origem: as 6 pás numa peça só, o anel vazio e o miolo (preenchimento par-ímpar).
    static readonly Geometry Desenho = Congelar(Geometry.Parse(
        "M-7.7,-99.7 7.7,-99.7 15,-98.8 28.1,-95.9 33.4,-94.1 34.3,-93.3 34,-91.5 28.1,-86.9 21.4,-80.1 16.8,-74.6 11.8,-67.6 9.2,-63.2 4.8,-54.2 0.7,-42.2 1,-40.8 6.6,-40.5 11.5,-48.4 18.8,-55.9 24.1,-60 30.5,-64.1 42.1,-69.6 50,-72 54.4,-72.6 59.9,-72.3 64,-71.4 70.7,-68.5 74.5,-65.9 78.6,-61.8 82.7,-56.2 87.3,-48.6 91.1,-41.1 93.8,-34.6 96.4,-26.5 98.1,-18.9 98.1,-17.4 97.3,-16.6 95.8,-16.6 89.1,-19.2 79.2,-21.8 65.8,-23.6 55.6,-23.6 49.4,-23 39.8,-21.2 35.7,-19.8 38.3,-14.5 44.8,-14.5 49.4,-13.9 56.4,-12.2 63.1,-9.6 73.1,-4.3 81.2,1.5 87.6,7.6 90.6,11.7 92.6,15.8 93.8,19.3 94.6,24.6 94.3,31.3 92.6,37.7 87.9,47.6 84.1,54 79.2,61 71.3,70.1 64.6,76.2 63.4,76.2 62.6,75.6 61.4,68.6 59.3,60.4 56.1,51.4 51.8,42.4 43.6,30.1 37.8,23.4 35.1,21.1 31.6,26 34.3,30.1 36,33.9 38.9,43.5 40.1,52.9 40.1,64.2 39.2,71.5 37.8,77.9 36,82.6 33.7,86.7 29,91.9 24.6,95.1 19.7,97.5 15.6,98.7 5.7,99.8 -5.7,99.8 -16.2,98.7 -26.7,96.3 -33.1,94.3 -34,93.7 -34.3,92.2 -22.6,81.4 -17.1,75 -11.5,67.1 -4.8,54.3 -1.3,44.4 -0.7,42.1 -1,40.9 -6.6,40.3 -8,43.2 -13.6,50.8 -20,56.9 -28.7,63.1 -37.5,67.7 -42.4,69.8 -49.2,71.8 -52.7,72.4 -59.1,72.4 -64.6,71.2 -71,68.3 -73.9,66.3 -77.7,62.8 -82.4,56.6 -86.8,49.6 -90.3,42.9 -93.5,35.4 -96.1,27.5 -98.2,18.7 -98.2,17.6 -97,16.4 -82.4,21.1 -68.1,23.4 -58.5,23.7 -50.3,23.1 -41.6,21.6 -35.7,19.9 -38.4,14.4 -46.2,14.4 -52.9,13.2 -60.8,10.6 -69.9,6.2 -79.2,0.1 -88.2,-8.4 -90.9,-12.2 -93.2,-17.4 -94.4,-22.4 -94.7,-28.2 -93.2,-36.1 -87.4,-48.6 -81.2,-58.3 -75.7,-65.3 -65.2,-75.8 -63.7,-76.4 -63.2,-76.1 -62.3,-75.2 -61.7,-70.2 -59.4,-60.6 -55.6,-50.1 -52.7,-44 -49.4,-38.4 -44.2,-30.9 -39.8,-25.6 -35.2,-20.9 -31.7,-25.9 -35.4,-32.6 -38.1,-39.9 -39.2,-45.1 -40.1,-53.3 -39.8,-67 -38.7,-74.3 -36.6,-81.3 -34.9,-84.8 -31.9,-88.9 -28.4,-92.4 -25.2,-94.7 -21.4,-96.8 -17.4,-98.2 -13.3,-99.1 -8,-99.4Z"
        + "M32.3,0A32.3,32.3 0 1 1 -32.3,0A32.3,32.3 0 1 1 32.3,0Z"
        + "M21.3,0A21.3,21.3 0 1 1 -21.3,0A21.3,21.3 0 1 1 21.3,0Z"));

    static Geometry Congelar(Geometry g) { g.Freeze(); return g; }

    public static Geometry Pas(double raio) =>
        Congelar(new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { Desenho }, Transform = new ScaleTransform(raio / 100, raio / 100) });

    // Bitmap comum e não BitmapCache: com ele, depois de perder o dispositivo Direct3D, a janela já ficou com a imagem parada.
    public static BitmapSource Imagem(double raio, Brush cor, double pontosPorUnidade)
    {
        double escala = 2 * pontosPorUnidade;
        int lado = (int)Math.Ceiling(2 * raio * escala);
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(raio, raio));
            dc.DrawGeometry(cor, null, Pas(raio));
        }
        var imagem = new RenderTargetBitmap(lado, lado, 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        imagem.Render(v);
        imagem.Freeze();
        return imagem;
    }
}
