import { randomUUID } from 'node:crypto';

import { expect, it } from 'vitest';

import {
  describeIfRest,
  registerAndLogin,
  restApiUrl,
} from './rest-test-client';

const origin = 'http://localhost:3000';
const unauthorized = 401;
const forbidden = 403;

function request(path: string, token?: string, data?: object) {
  return fetch(`${restApiUrl}${path}`, {
    body: data && JSON.stringify(data),
    headers: {
      ...(token && { Cookie: `metaspesa_session=${token}` }),
      ...(data && { 'Content-Type': 'application/json', Origin: origin }),
    },
    method: data ? 'POST' : 'GET',
  });
}

describeIfRest('catalog administration REST integration', () => {
  it('lets a signed-in Catalog Admin register a Market and a Brand', async () => {
    const created = 201;
    const { token } = await registerAndLogin({
      password: 'SecurePass1!',
      username: 'integration_catalog_admin',
    });
    const suffix = randomUUID();
    expect(
      (await request('/markets', token, { name: `REST Market ${suffix}` }))
        .status,
    ).toBe(created);
    expect(
      (await request('/brands', token, { name: `REST Brand ${suffix}` }))
        .status,
    ).toBe(created);
  });

  it('requires a Catalog Admin for both registration operations', async () => {
    const { token } = await registerAndLogin();
    const routes = [
      ['/markets', { name: 'Forbidden Market' }],
      ['/brands', { name: 'Forbidden Brand' }],
    ] as const;

    for (const [path, data] of routes) {
      expect((await request(path, undefined, data)).status).toBe(unauthorized);
      expect((await request(path, token, data)).status).toBe(forbidden);
    }
  });
});
