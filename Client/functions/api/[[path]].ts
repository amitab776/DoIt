interface Env {
  API_ORIGIN?: string;
}

export const onRequest: PagesFunction<Env> = async (context) => {
  const apiOrigin = context.env.API_ORIGIN;
  if (!apiOrigin) {
    return new Response(
      JSON.stringify({ title: 'Proxy misconfigured', detail: 'API_ORIGIN is not set.' }),
      { status: 500, headers: { 'Content-Type': 'application/problem+json' } }
    );
  }

  const incomingUrl = new URL(context.request.url);
  const targetUrl = new URL(incomingUrl.pathname + incomingUrl.search, apiOrigin);

  const headers = new Headers(context.request.headers);
  headers.delete('host');

  const init: RequestInit = {
    method: context.request.method,
    headers,
    redirect: 'manual',
  };

  if (context.request.method !== 'GET' && context.request.method !== 'HEAD') {
    init.body = context.request.body;
  }

  return fetch(targetUrl.toString(), init);
};
