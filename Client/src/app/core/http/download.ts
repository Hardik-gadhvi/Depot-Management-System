/**
 * Hands a downloaded file to the browser.
 *
 * The file cannot be fetched with a plain `<a href>` to the endpoint: the access
 * token is held in memory and attached by the auth interceptor, and a
 * browser-initiated navigation carries neither. So the response is fetched as a
 * blob through the normal HttpClient pipeline and handed over from memory here.
 *
 * The object URL is revoked immediately after the click. The browser has already
 * taken its own reference to the data by then, and leaving it alive keeps the
 * whole file in memory for the lifetime of the document.
 */
export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');

  link.href = url;
  link.download = fileName;

  // Appending is required by Firefox, which ignores a click on a detached node.
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);

  URL.revokeObjectURL(url);
}

/**
 * Names an export after what it contains and when it was taken.
 *
 * Named on the client rather than read from the server's Content-Disposition:
 * that header is not readable cross-origin unless the API opts into exposing it,
 * and a CORS change is a poor trade for a filename. The server still sets it, so
 * anything calling the endpoint directly gets a sensible name too.
 */
export function exportFileName(subject: string): string {
  const today = new Date().toISOString().slice(0, 10);
  return `${subject}-${today}.csv`;
}
