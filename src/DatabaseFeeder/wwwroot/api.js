import { ApiPath } from './constants.js';

export const get = path => send(path);
export const post = (path, body = {}) => send(path, { method: 'POST', body });
export const put = (path, body) => send(path, { method: 'PUT', body });

/** Errors come back as ProblemDetails JSON; its detail is shown to the user. */
async function send(path, { method = 'GET', body } = {}) {
  const options = body === undefined
    ? { method }
    : { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) };

  const response = await fetch(`${ApiPath.Root}/${path}`, options);
  const content = await response.text();
  const data = content ? JSON.parse(content) : null;

  if (!response.ok) throw new Error(data?.detail ?? `Request failed (${response.status}).`);
  return data;
}
