using SetupHub.Nucleo;
using Microsoft.Win32;

namespace SetupHub.Servico.Hardware;

static class SistemaBasico
{
    public static void Preencher(InfoSistema s)
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            s.Placa = $"{k?.GetValue("BaseBoardManufacturer")} {k?.GetValue("BaseBoardProduct")}".Trim();
            s.Bios = k?.GetValue("BIOSVersion")?.ToString() ?? "";
            s.BiosData = k?.GetValue("BIOSReleaseDate")?.ToString() ?? "";
            // O Windows guarda a data no formato americano (mês/dia/ano).
            if (DateTime.TryParseExact(s.BiosData, "MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d))
                s.BiosData = d.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception e) { Registro.Erro("Sistema: placa e BIOS", e); }
        try
        {
            using var w = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            s.Windows = $"{w?.GetValue("ProductName")} {w?.GetValue("DisplayVersion")} ({w?.GetValue("CurrentBuild")}.{w?.GetValue("UBR")})";
            if (int.TryParse(w?.GetValue("CurrentBuild")?.ToString(), out var b) && b >= 22000) s.Windows = s.Windows.Replace("Windows 10", "Windows 11");
        }
        catch (Exception e) { Registro.Erro("Sistema: versão do Windows", e); }
        try
        {
            var mods = new LibreHardwareMonitor.Hardware.SMBios().MemoryDevices.Where(m => m.Size > 0).ToList();
            if (mods.Count > 0)
            {
                s.MemoriaModulos = string.Join(", ", mods.GroupBy(m => (m.Size, Fab: m.ManufacturerName?.Trim(), Peca: m.PartNumber?.Trim()))
                    .Select(g => $"{g.Count()} × {g.Key.Size / 1024} GB {g.Key.Fab} {g.Key.Peca}".Trim()));
                var v = mods.Max(m => m.ConfiguredSpeed);
                if (v > 0 && s.MemoriaPerfil.Length == 0) s.MemoriaPerfil = $"{v} MT/s";
            }
        }
        catch (Exception e) { Registro.Erro("Sistema: módulos de memória", e); }
    }
}
