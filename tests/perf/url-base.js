// URL base de los guiones de k6 sin la barra final. Sin expresión regular: un cuantificador seguido de `$` tarda tiempo cuadrático (S8786).
export function sinBarraFinal(texto) {
  let fin = texto.length;
  while (fin > 0 && texto.charCodeAt(fin - 1) === 47) fin -= 1;
  return texto.slice(0, fin);
}
