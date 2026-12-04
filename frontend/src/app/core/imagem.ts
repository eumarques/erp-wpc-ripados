/** Foto pronta para envio: JPEG reduzido + prévia em data URL (a CSP de produção não aceita blob:). */
export interface ImagemReduzida { blob: Blob; previa: string; }

/**
 * Reduz a foto no próprio navegador (lado maior até `maximo` px, JPEG 85%), para não enviar
 * fotos de celular de vários MB. Rejeita arquivos que não sejam imagem.
 */
export async function reduzirImagem(arquivo: File, maximo = 800): Promise<ImagemReduzida> {
  if (!arquivo.type.startsWith('image/')) throw new Error('Escolha um arquivo de imagem (JPG, PNG ou WebP).');
  const bitmap = await createImageBitmap(arquivo).catch(() => { throw new Error('Não foi possível ler a imagem.'); });
  const escala = Math.min(1, maximo / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(bitmap.width * escala);
  canvas.height = Math.round(bitmap.height * escala);
  const ctx = canvas.getContext('2d')!;
  ctx.fillStyle = '#fff'; // PNG com transparência vira fundo branco no JPEG
  ctx.fillRect(0, 0, canvas.width, canvas.height);
  ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  bitmap.close();
  const previa = canvas.toDataURL('image/jpeg', 0.85);
  const blob = await new Promise<Blob>((ok, falha) =>
    canvas.toBlob(b => b ? ok(b) : falha(new Error('Não foi possível converter a imagem.')), 'image/jpeg', 0.85));
  return { blob, previa };
}
