export default {
  async fetch(request, env) {
    const url = new URL(request.url);

    if (url.pathname.startsWith('/api/')) {
      if (!env.API_ORIGIN) {
        return new Response(
          JSON.stringify({ title: 'Proxy misconfigured', detail: 'API_ORIGIN is not set.' }),
          { status: 500, headers: { 'Content-Type': 'application/problem+json' } }
        );
      }

      const targetUrl = new URL(url.pathname + url.search, env.API_ORIGIN);
      const headers = new Headers(request.headers);
      headers.delete('host');

      const init = {
        method: request.method,
        headers,
        redirect: 'manual',
      };

      if (request.method !== 'GET' && request.method !== 'HEAD') {
        init.body = request.body;
      }

      try {
        return await fetch(targetUrl.toString(), init);
      } catch {
        return new Response(
          JSON.stringify({
            title: 'Upstream API unreachable',
            detail: 'The backend server did not respond in time. Please retry in a moment.',
          }),
          { status: 502, headers: { 'Content-Type': 'application/problem+json' } }
        );
      }
    }

    return env.ASSETS.fetch(request);
  },
};
