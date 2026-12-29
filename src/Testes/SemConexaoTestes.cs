using System.Net.Http;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class SemConexaoTestes
{
    [Fact]
    public void Sem_internet_nao_conta_como_defeito()
    {
        Assert.True(Lancamentos.SemConexao(new HttpRequestException(HttpRequestError.NameResolutionError)));
        Assert.True(Lancamentos.SemConexao(new TaskCanceledException()));
        Assert.False(Lancamentos.SemConexao(new HttpRequestException(HttpRequestError.SecureConnectionError)));
        Assert.False(Lancamentos.SemConexao(new ErroSetupHub("o GitHub respondeu com o código 500")));
    }
}
