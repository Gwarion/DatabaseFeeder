/** Calls the feeder API under api/. A failed call throws an Error carrying the ProblemDetails detail and stack trace, ready to show to the user. */
import { ApiPath } from './constants.js';

export const get = path => send(path);
export const post = (path, body = {}) => send(path, { method: 'POST', body });
export const put = (path, body) => send(path, { method: 'PUT', body });

async function send(path, { method = 'GET', body } = {}) {
  const options = body === undefined
    ? { method }
    : { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) };

  const response = await fetch(`${ApiPath.Root}/${path}`, options);
  const content = await response.text();
  const data = content ? JSON.parse(content) : null;

  if (!response.ok) {
    const error = new Error(data?.detail ?? `Request failed (${response.status}).`);
    error.stackTrace = data?.stackTrace;
    throw error;
  }

  return data;
}
