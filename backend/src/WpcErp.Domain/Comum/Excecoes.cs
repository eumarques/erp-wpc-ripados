namespace WpcErp.Domain.Comum;

/// <summary>Violação de regra de negócio (HTTP 400). A mensagem é exibida ao usuário.</summary>
public class RegraNegocioException(string mensagem) : Exception(mensagem);

/// <summary>Conflito com o estado atual, ex.: duplicidade ou estoque insuficiente (HTTP 409).</summary>
public sealed class ConflitoException(string mensagem) : RegraNegocioException(mensagem);

/// <summary>Registro inexistente (HTTP 404).</summary>
public sealed class NaoEncontradoException(string mensagem) : Exception(mensagem);
