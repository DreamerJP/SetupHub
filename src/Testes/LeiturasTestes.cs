using System.IO;
using System.Text.Json;
using SetupHub.Nucleo;
using SetupHub.Servico.Hardware;
using Xunit;

namespace SetupHub.Testes;

public sealed class LeiturasTestes
{
    [Theory]
    [InlineData("v1.56", "1.55.0", true)]
    [InlineData("v1.55", "1.55.0", false)]
    [InlineData("v1.54", "1.55.0", false)]
    [InlineData("v1.10", "1.9.0", true)]
    [InlineData("v2.0", "1.71.0", true)]
    [InlineData("v2.01", "2.0.0", true)]
    [InlineData("v2.01", "2.01.0", false)]
    [InlineData("teste", "1.55.0", false)]
    public void Versao_nova_so_quando_maior_que_a_instalada(string tag, string instalada, bool nova) =>
        Assert.Equal(nova, Lancamentos.MaisNova(tag, instalada));

    [Theory]
    [InlineData(20, "menos de 1 min")]
    [InlineData(25 * 60 + 40, "25 min")]
    [InlineData(3600, "1 h 00 min")]
    [InlineData(27 * 3600 + 300, "27 h 05 min")]
    public void Duracao_por_extenso(int segundos, string texto) => Assert.Equal(texto, Formato.Duracao(TimeSpan.FromSeconds(segundos)));

    [Fact]
    public void Versao_mostrada_e_a_do_projeto() => Assert.Equal(VersaoDoProjeto(), Produto.Versao);

    static string VersaoDoProjeto()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "src", "Directory.Build.props"))) pasta = pasta.Parent;
        var texto = File.ReadAllText(Path.Combine(pasta!.FullName, "src", "Directory.Build.props"));
        return System.Text.RegularExpressions.Regex.Match(texto, @"<Version>(\d+\.\d+)\.").Groups[1].Value;
    }

    [Theory]
    [InlineData(80.0, 110.0, null, 80.0, 110.0, false)]
    [InlineData(80.0, null, 97.0, 60.0, 97.0, true)]
    [InlineData(null, null, 97.0, 60.0, 97.0, true)]
    [InlineData(80.0, null, null, 80.0, null, false)]
    [InlineData(null, null, null, 60.0, null, true)]
    public void Temperatura_da_placa_sai_com_o_limite_da_mesma_medida(double? quente, double? limiteQuente, double? limiteNucleo, double temp, double? limite, bool noNucleo)
    {
        var f = new Faixas();
        if (limiteQuente is double q) f.Campos["placaDeVideo.limiteQuente"] = new() { Disponivel = true, Atual = q };
        if (limiteNucleo is double n) f.Campos["placaDeVideo.limiteNucleo"] = new() { Disponivel = true, Atual = n };
        Assert.Equal((temp, limite, noNucleo), new LeituraGpu { Temp = 60, TempQuente = quente }.ComLimite(f));
    }

    static Dictionary<string, string> Monitor(string hex)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            Edid.Escrever(w, Convert.FromHexString(hex));
            w.WriteEndObject();
        }
        return JsonDocument.Parse(ms.ToArray()).RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString());
    }

    // Fichas reais de dois monitores, com o número de série já zerado.
    const string MonitorDisplayPort =
        "00FFFFFFFFFFFF0031030024000000001E1E0104A5351E783F64F5AD5049A322135054BFEF80D1C0B30095008180714F81C08140A9C0023A801871382D40582C45000F282100001EA46B80A070381840302035000F282100001A000000FD003E90BABA28010A202020202020000000FC004632344D0A202020202020202001EF020324F14E900102030405111213141F223F402309070783010000681A000001013E90002B8180A070381840302035000F282100001ABC49801871384040302035000F282100001A000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000005F";
    const string MonitorHdmi =
        "00FFFFFFFFFFFF004CF40024000000003323010380351E782AEE91A3544C99260F5054210800714081C081809500A9C0B300D1CF01018E4480A070382D40582C25000F282100001E000000FC0048444D490A2020202020202020000000FF0000000000000000000000000000000000FD0030641E8C22000A202020202020011F020336B4479001020304131FE200D5E305C00067030C0010003844E6060501626200681A000001013064E66AD85DC401440001000000685B80A070382D40302025000F282100001E141D56A050002D30302035000F282100001E023A801871382D40302035000F282100001E00000000000000000000000000000000000000A9";

    [Fact]
    public void Ficha_do_monitor_traz_modelo_e_faixas()
    {
        var m = Monitor(MonitorDisplayPort);
        Assert.Equal("F24M", m["modelo"]);
        Assert.Equal("62 a 144", m["faixaVerticalHz"]);
        Assert.Equal("de 62 a 144 Hz", m["freeSync"]);
        Assert.False(m.ContainsKey("hdmiVrr"));
    }

    [Fact]
    public void Monitor_sem_faixa_variavel_pelo_hdmi_diz_que_nao_informou()
    {
        var m = Monitor(MonitorHdmi);
        Assert.Equal("de 48 a 100 Hz", m["freeSync"]);
        Assert.Equal("não informado pelo monitor", m["hdmiVrr"]);
        Assert.Equal("True", m["hdr"]);
    }

    [Fact]
    public void Limites_vem_da_ficha_do_monitor()
    {
        var ficha = Convert.FromHexString(MonitorDisplayPort);
        Assert.Equal(new FaixaDoMonitor(62, 144, 186, 186, 400), Edid.Faixa(ficha));
        Assert.Equal((1920, 1080), Edid.Preferida(ficha));
        Assert.Equal((1920, 1080), Edid.Preferida(Convert.FromHexString(MonitorHdmi)));
    }

    [Fact]
    public void Sincronia_variavel_vem_da_ficha_do_monitor()
    {
        var ficha = Convert.FromHexString(MonitorDisplayPort);
        Assert.True(Edid.InformaSincroniaVariavel(ficha));
        Assert.False(Edid.InformaSincroniaVariavel(ficha[..128]));
    }
}
