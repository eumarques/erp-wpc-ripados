import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, throwError } from 'rxjs';
import { SessaoService } from '../auth/sessao.service';

/** Tratamento global: sessão expirada volta ao login; falta de permissão avisa o usuário. */
export const erroInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const snack = inject(MatSnackBar);
  const sessao = inject(SessaoService);

  return next(req).pipe(
    catchError((erro: unknown) => {
      if (erro instanceof HttpErrorResponse && !req.url.startsWith('/api/auth/')) {
        if (erro.status === 401) {
          sessao.limpar();
          router.navigate(['/login']);
        } else if (erro.status === 403) {
          snack.open('Você não tem permissão para esta operação.', 'OK', { duration: 5000 });
        } else if (erro.status === 429) {
          snack.open('Muitas requisições. Aguarde um minuto.', 'OK', { duration: 5000 });
        }
      }
      return throwError(() => erro);
    }),
  );
};
