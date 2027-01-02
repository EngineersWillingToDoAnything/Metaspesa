import { randomUUID } from 'node:crypto';

import { expect, it } from 'vitest';

import {
  describeIfRest,
  registerAndLogin,
  restApiUrl,
} from './rest-test-client';

describeIfRest('auth REST integration', () => {
  it('returns an HttpOnly session token after registration and login', async () => {
    const response = await registerAndLogin();

    expect(response.httpOnly).toBe(true);
  });

  it('returns expiration after registration and login', async () => {
    const response = await registerAndLogin();

    expect(response.expirationInUtc).not.toBe('');
  });

  it('signs in with surrounding whitespace in an existing username', async () => {
    const account = await registerAndLogin();

    await expect(
      registerAndLogin({
        password: 'SecurePass1!',
        username: `  ${account.username}  `,
      }),
    ).resolves.toMatchObject({ httpOnly: true });
  });

  it('requires a display name at registration and persists changes to the current profile', async () => {
    const ok = 200;
    const created = 201;
    const noContent = 204;
    const badRequest = 400;
    const unauthorized = 401;
    const origin = 'http://localhost:3000';
    const password = 'SecurePass1!';
    const account = () => ({
      password,
      username: `profile_${randomUUID().replaceAll('-', '_')}`,
    });
    const first = account();
    const second = account();
    const originalName = 'Alex';
    const displayName = 'Alex Lee';
    const oversizedLength = 256;
    const oversizedName = 'A'.repeat(oversizedLength);
    const postRegistration = (body: object) =>
      fetch(`${restApiUrl}/auth/registrations`, {
        body: JSON.stringify(body),
        headers: { 'Content-Type': 'application/json', Origin: origin },
        method: 'POST',
      });
    const read = (token?: string) =>
      fetch(`${restApiUrl}/auth/profile`, {
        headers: token ? { Cookie: `metaspesa_session=${token}` } : {},
      });
    const edit = (name: string, token?: string) =>
      fetch(`${restApiUrl}/auth/profile`, {
        body: JSON.stringify({ displayName: name }),
        headers: {
          'Content-Type': 'application/json',
          Origin: origin,
          ...(token ? { Cookie: `metaspesa_session=${token}` } : {}),
        },
        method: 'PATCH',
      });

    expect((await read()).status).toBe(unauthorized);
    expect((await edit(displayName)).status).toBe(unauthorized);
    expect((await postRegistration(first)).status).toBe(badRequest);
    expect(
      (await postRegistration({ ...first, displayName: null })).status,
    ).toBe(badRequest);
    expect(
      (await postRegistration({ ...first, displayName: '  ' })).status,
    ).toBe(badRequest);
    expect(
      (await postRegistration({ ...first, displayName: oversizedName })).status,
    ).toBe(badRequest);
    expect(
      (await postRegistration({ ...first, displayName: originalName })).status,
    ).toBe(created);
    expect((await postRegistration({ ...second, displayName })).status).toBe(
      created,
    );

    const { token } = await registerAndLogin(first);
    const original = await read(token);
    expect(original.status).toBe(ok);
    const profile = await original.json();
    expect(profile).toEqual({
      displayName: originalName,
      id: expect.any(String),
      username: first.username,
    });
    expect((await edit('   ', token)).status).toBe(badRequest);
    expect((await edit(oversizedName, token)).status).toBe(badRequest);
    expect((await edit(`  ${displayName}  `, token)).status).toBe(noContent);
    const newSession = await registerAndLogin(first);
    const updated = await read(newSession.token);
    expect(await updated.json()).toEqual({
      ...profile,
      displayName,
    });

    const other = await registerAndLogin(second);
    const otherResponse = await read(other.token);
    const otherProfile = await otherResponse.json();
    expect(otherProfile).toEqual({
      displayName,
      id: expect.any(String),
      username: second.username,
    });
    expect(otherProfile.id).not.toBe(profile.id);

    expect((await edit('Second Shopper', other.token)).status).toBe(noContent);
    const firstProfile = await read(newSession.token);
    expect(await firstProfile.json()).toEqual({ ...profile, displayName });
  });
});
