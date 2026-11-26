import { HttpErrorResponse } from '@angular/common/http';

/** Extrai a mensagem de um ProblemDetails (RFC 9457) ou de erros de validação do ASP.NET Core. */
export function mensagemErro(erro: unknown, padrao = 'Não foi possível concluir a operação.'): string {
  if (!(erro instanceof HttpErrorResponse)) return padrao;
  if (erro.status === 0) return 'Sem conexão com o servidor. Verifique sua internet.';

  const corpo = erro.error as { detail?: string; title?: string; errors?: Record<string, string[]> } | null;
  if (corpo?.errors) {
    const mensagens = Object.values(corpo.errors).flat();
    if (mensagens.length) return mensagens.join(' ');
  }
  return corpo?.detail ?? (erro.status >= 500 ? 'Erro interno no servidor. Tente novamente.' : padrao);
}
