export async function request(path, body) {
  const options = body === undefined ? undefined : {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
  };
  const response = await fetch(`api/feeder/${path}`, options);
  const content = await response.text();
  let data;
  try { data = content ? JSON.parse(content) : null; }
  catch { throw new Error(`Unexpected server response (${response.status}).`); }
  if (!response.ok) throw new Error(data?.error || data?.detail || `Request failed (${response.status}).`);
  return data;
}
