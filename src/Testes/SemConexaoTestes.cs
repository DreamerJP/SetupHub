using System.Net.Http;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class SemConexaoTestes
{
    [Fact]
    public void Sem_internet_nao_conta_como_defeito()
    {
        Assert.Equal("sem conexão com a internet", Lancamentos.FalhaDeRede(new HttpRequestException(HttpRequestError.NameResolutionError)));
        Assert.Equal("o site não respondeu a tempo", Lancamentos.FalhaDeRede(new TaskCanceledException()));
        Assert.Null(Lancamentos.FalhaDeRede(new HttpRequestException(HttpRequestError.SecureConnectionError)));
        Assert.Null(Lancamentos.FalhaDeRede(new ErroSetupHub("o GitHub respondeu com o código 500")));
    }
}
