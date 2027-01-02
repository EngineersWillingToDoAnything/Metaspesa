import { expect, it } from 'vitest';

import RestShoppingApiService from '@/infrastructure/rest-shopping-api-service';
import {
  defaultShoppingListAppearance,
  type ProductMessage,
} from '@/lib/shopping-list-contracts';

import {
  describeIfRest,
  marketClient,
  registerAndLogin,
  restApiUrl,
} from './rest-test-client';

const badRequestStatus = 400;
const noContentStatus = 204;

async function expectInvalidListNames(
  token: string,
  path: string,
  method: 'POST' | 'PATCH',
) {
  const invalidListNames = [{ name: '' }, { name: ' \t\n ' }];
  const requests =
    method === 'POST'
      ? [{}, { name: null }, ...invalidListNames]
      : invalidListNames;
  for (const data of requests) {
    const response = await fetch(`${restApiUrl}${path}`, {
      body: JSON.stringify({
        ...(method === 'POST' ? defaultShoppingListAppearance : {}),
        ...data,
      }),
      headers: {
        Authorization: `Bearer ${token}`,
        'Content-Type': 'application/json',
        Origin: 'http://localhost:3000',
      },
      method,
    });

    expect(response.status).toBe(badRequestStatus);
    await expect(response.json()).resolves.toMatchObject({
      code: 'ShoppingList.Name.Invalid',
    });
  }
}

function shoppingClient(token: string): RestShoppingApiService {
  return new RestShoppingApiService(token, restApiUrl, (input, init) => {
    const headers = new Headers(init.headers);
    headers.set('Origin', 'http://localhost:3000');
    return fetch(input, { ...init, headers });
  });
}

async function createShoppingList(name: string) {
  const { token } = await registerAndLogin();
  const client = shoppingClient(token);
  const listId = await client.createShoppingList(
    name,
    defaultShoppingListAppearance,
  );
  return { client, listId, token };
}

async function getMarketProducts(
  token: string,
  count: number,
): Promise<ProductMessage[]> {
  const response = await marketClient(token).getMarketProducts({
    page: 1,
    pageSize: 20,
    search: 'Integration',
  });
  const fixtures = [
    {
      market: 'Integration Market A',
      name: 'Integration Milk 1L',
      price: 1.25,
      quantity: { amount: 1000, unit: 'ml' },
    },
    {
      market: 'Integration Market A',
      name: 'Integration Bread',
      price: 2.1,
      quantity: { amount: 1, unit: 'unit' },
    },
  ];
  return fixtures.slice(0, count).map(fixture => {
    const product = response.items.find(
      value =>
        value.market.name === fixture.market && value.name === fixture.name,
    );
    const format = product?.formats.find(
      value =>
        value.quantity.amount === fixture.quantity.amount &&
        value.quantity.unit === fixture.quantity.unit,
    );
    if (
      !product ||
      !format ||
      product.brand !== 'Integration Brand' ||
      format.currentPrice.amount !== fixture.price ||
      format.id.length === 0
    ) {
      throw new Error(
        `Missing or changed integration fixture: ${fixture.name}.`,
      );
    }
    return {
      checked: false,
      name: fixture.name,
      price: fixture.price,
      productFormatUid: format.id,
      quantity: `1 × ${fixture.quantity.amount} ${fixture.quantity.unit}`,
    };
  });
}

describeIfRest('shopping REST integration', () => {
  it('grants ownership once, resolves other pending invitations and protects recipient actions', async () => {
    const pendingInviteCount = 3;
    const { client, listId } = await createShoppingList('Shared groceries');
    const recipient = await registerAndLogin();
    const outsider = await registerAndLogin();
    const guest = shoppingClient(recipient.token);
    const stranger = shoppingClient(outsider.token);
    const privateListId = await guest.createShoppingList(
      'Shared groceries',
      defaultShoppingListAppearance,
    );

    await expect(client.getListSharing(listId)).resolves.toMatchObject({
      invitations: [],
      owners: [expect.objectContaining({ displayName: 'Integration Shopper' })],
    });
    await expect(
      client.inviteShopper(listId, `${recipient.username}_missing`),
    ).rejects.toMatchObject({
      code: 'ShoppingList.Invitation.Recipient.NotFound',
    });
    await client.inviteShopper(listId, recipient.username.toUpperCase());
    await client.inviteShopper(listId, recipient.username);
    await client.inviteShopper(listId, recipient.username);
    await expect
      .poll(() => guest.getInvitations())
      .toHaveLength(pendingInviteCount);
    const [first, second, third] = await guest.getInvitations();
    expect(first).toMatchObject({ listName: 'Shared groceries', seen: false });
    await expect(guest.getShoppingList(listId)).rejects.toMatchObject({
      status: 404,
    });
    await expect(guest.getListSharing(listId)).rejects.toMatchObject({
      status: 404,
    });
    await expect(
      guest.updateShoppingList(listId, { color: 'blue' }),
    ).rejects.toMatchObject({ status: 404 });
    await expect(
      guest.inviteShopper(listId, outsider.username),
    ).rejects.toMatchObject({ status: 404 });
    await expect(
      stranger.respondToInvitation(first.id, 'accept'),
    ).rejects.toMatchObject({
      code: 'ShoppingList.Invitation.NotFound',
      status: 404,
    });
    await expect(
      stranger.respondToInvitation(crypto.randomUUID(), 'accept'),
    ).rejects.toMatchObject({
      code: 'ShoppingList.Invitation.NotFound',
      status: 404,
    });

    await expect(
      stranger.markInvitationsSeen([first.id]),
    ).rejects.toMatchObject({
      code: 'ShoppingList.Invitation.NotFound',
      status: 404,
    });
    await expect(
      guest.markInvitationsSeen([first.id, crypto.randomUUID()]),
    ).rejects.toMatchObject({
      code: 'ShoppingList.Invitation.NotFound',
      status: 404,
    });
    expect(await guest.getInvitations()).toContainEqual(
      expect.objectContaining({ id: first.id, seen: false }),
    );
    await guest.respondToInvitation(third.id, 'decline');
    await guest.markInvitationsSeen([third.id, first.id, first.id]);
    const inbox = await shoppingClient(recipient.token).getInvitations();
    expect(inbox).toEqual(
      expect.arrayContaining([
        expect.objectContaining({ id: first.id, seen: true }),
        expect.objectContaining({ id: second.id, seen: false }),
      ]),
    );
    expect(await guest.getInvitations()).toHaveLength(2);
    await guest.respondToInvitation(first.id, 'accept');
    await expect(
      guest.respondToInvitation(first.id, 'accept'),
    ).rejects.toMatchObject({
      code: 'ShoppingList.Invitation.AlreadyResolved',
      status: 409,
    });
    await expect.poll(() => guest.getInvitations()).toEqual([]);
    await expect(
      guest.respondToInvitation(second.id, 'accept'),
    ).rejects.toMatchObject({
      code: 'ShoppingList.Invitation.AlreadyResolved',
      status: 409,
    });
    await expect
      .poll(() => guest.getShoppingListSummaries())
      .toContainEqual(expect.objectContaining({ id: listId }));
    await expect(guest.getShoppingListSummaries()).resolves.toEqual(
      expect.arrayContaining([
        {
          coOwnerLabels: [],
          color: 'green',
          icon: 'cart',
          id: privateListId,
          itemCount: 0,
          name: 'Shared groceries',
        },
        {
          coOwnerLabels: ['Integration Shopper'],
          color: 'green',
          icon: 'cart',
          id: listId,
          itemCount: 0,
          name: 'Shared groceries',
        },
      ]),
    );
    await guest.updateShoppingList(listId, {
      color: 'purple',
      icon: 'bag',
    });
    await guest.updateShoppingList(listId, { name: 'Renamed together' });
    await guest.inviteShopper(listId, outsider.username);
    await expect
      .poll(async () => (await client.getListSharing(listId)).invitations)
      .toHaveLength(pendingInviteCount + 1);
    const sharing = await client.getListSharing(listId);
    expect(sharing.owners).toHaveLength(2);
    expect(
      sharing.invitations
        .map(invite => invite.status)
        .sort((left, right) => left.localeCompare(right)),
    ).toEqual(['Accepted', 'Declined', 'Pending', 'Resolved']);
    await expect(client.getShoppingList(listId)).resolves.toMatchObject({
      name: 'Renamed together',
    });
    for (const owner of [client, guest]) {
      await expect(owner.getShoppingListSummaries()).resolves.toContainEqual({
        coOwnerLabels: ['Integration Shopper'],
        color: 'purple',
        icon: 'bag',
        id: listId,
        itemCount: 0,
        name: 'Renamed together',
      });
    }
  });

  it('rejects shopping list reads without authentication', async () => {
    const client = new RestShoppingApiService(undefined, restApiUrl);

    await expect(client.getShoppingListSummaries()).rejects.toMatchObject({
      status: 401,
    });
  });

  it('rejects missing, null, empty and whitespace-only list names', async () => {
    const { token } = await registerAndLogin();

    await expectInvalidListNames(token, '/shopping-lists', 'POST');
  });

  it('persists the trimmed name of a new list', async () => {
    const { client, listId } = await createShoppingList(' \tWeekly\n ');

    await expect(client.getShoppingList(listId)).resolves.toMatchObject({
      id: listId,
      name: 'Weekly',
    });
    await expect(client.getShoppingListSummaries()).resolves.toContainEqual({
      coOwnerLabels: [],
      color: 'green',
      icon: 'cart',
      id: listId,
      itemCount: 0,
      name: 'Weekly',
    });
  });

  it('rejects a supplied blank name and preserves the saved name', async () => {
    const { token } = await registerAndLogin();
    const client = shoppingClient(token);
    const listId = await client.createShoppingList(
      'Weekly',
      defaultShoppingListAppearance,
    );

    await expectInvalidListNames(token, `/shopping-lists/${listId}`, 'PATCH');
    await expect(client.getShoppingList(listId)).resolves.toMatchObject({
      name: 'Weekly',
    });
  });

  it('returns 404 for a blank rename when the list does not exist', async () => {
    const { token } = await registerAndLogin();
    const client = shoppingClient(token);

    await expect(
      client.updateShoppingList(crypto.randomUUID(), { name: '' }),
    ).rejects.toMatchObject({
      code: 'ShoppingList.NotFound',
      status: 404,
    });
  });

  it('returns the appearance supplied at creation', async () => {
    // Arrange
    const { token } = await registerAndLogin();
    const client = shoppingClient(token);
    const appearance = { color: 'orange', icon: 'pin' } as const;

    // Act
    const listId = await client.createShoppingList('Weekly', appearance);

    // Assert
    await expect(client.getShoppingListSummaries()).resolves.toContainEqual(
      expect.objectContaining({ ...appearance, id: listId }),
    );
  });

  it('rejects an unsupported icon when creating a list', async () => {
    // Arrange
    const { token } = await registerAndLogin();

    // Act
    const response = await fetch(`${restApiUrl}/shopping-lists`, {
      body: JSON.stringify({ color: 'green', icon: 'star', name: 'Weekly' }),
      headers: {
        Authorization: `Bearer ${token}`,
        'Content-Type': 'application/json',
        Origin: 'http://localhost:3000',
      },
      method: 'POST',
    });

    // Assert
    expect({
      problem: await response.json(),
      status: response.status,
    }).toMatchObject({
      problem: { code: 'ShoppingList.Icon.Invalid' },
      status: badRequestStatus,
    });
  });

  it('rejects an unsupported color when updating a list', async () => {
    // Arrange
    const { listId, token } = await createShoppingList('Weekly');

    // Act
    const response = await fetch(`${restApiUrl}/shopping-lists/${listId}`, {
      body: JSON.stringify({ color: 'red' }),
      headers: {
        Authorization: `Bearer ${token}`,
        'Content-Type': 'application/json',
        Origin: 'http://localhost:3000',
      },
      method: 'PATCH',
    });

    // Assert
    expect({
      problem: await response.json(),
      status: response.status,
    }).toMatchObject({
      problem: { code: 'ShoppingList.Color.Invalid' },
      status: badRequestStatus,
    });
  });

  it.each([
    { appearance: { color: 'green' }, missing: 'icon' },
    { appearance: { icon: 'cart' }, missing: 'color' },
  ])('requires $missing when creating a list', async ({ appearance }) => {
    // Arrange
    const { token } = await registerAndLogin();

    // Act
    const response = await fetch(`${restApiUrl}/shopping-lists`, {
      body: JSON.stringify({ name: 'Weekly', ...appearance }),
      headers: {
        Authorization: `Bearer ${token}`,
        'Content-Type': 'application/json',
        Origin: 'http://localhost:3000',
      },
      method: 'POST',
    });

    // Assert
    expect(response.status).toBe(badRequestStatus);
  });

  it('adds one unchecked package and returns both IDs in list detail', async () => {
    const { client, listId, token } =
      await createShoppingList('Integration Add');
    const [product] = await getMarketProducts(token, 1);

    const added = await fetch(`${restApiUrl}/shopping-lists/${listId}/items`, {
      body: JSON.stringify({
        items: [
          {
            amount: 1,
            checked: false,
            productFormatId: product.productFormatUid,
          },
        ],
      }),
      headers: {
        Authorization: `Bearer ${token}`,
        'Content-Type': 'application/json',
        Origin: 'http://localhost:3000',
      },
      method: 'POST',
    });
    expect(added.status).toBe(noContentStatus);

    await expect(client.getShoppingList(listId)).resolves.toMatchObject({
      products: [
        {
          amount: 1,
          checked: false,
          name: product.name,
          productFormatId: product.productFormatUid,
          shoppingItemId: expect.any(String),
        },
      ],
    });
  });

  it('updates only the requested shopping item fields', async () => {
    const { client, listId, token } =
      await createShoppingList('Integration Update');
    const [product] = await getMarketProducts(token, 1);
    await client.addItemsToList(listId, [product]);
    const [item] = (await client.getShoppingList(listId)).products;

    await client.updateItem(listId, item.shoppingItemId, {
      checked: true,
    });

    await expect(client.getShoppingList(listId)).resolves.toMatchObject({
      products: [{ ...item, checked: true }],
    });
  });

  it('removes one shopping item and preserves the other', async () => {
    const { client, listId, token } =
      await createShoppingList('Integration Remove');
    const [removedProduct, retainedProduct] = await getMarketProducts(token, 2);
    await client.addItemsToList(listId, [removedProduct, retainedProduct]);
    const items = (await client.getShoppingList(listId)).products;
    const removedItem = items.find(item => item.name === removedProduct.name);
    if (!removedItem) {
      throw new Error('Added shopping item was not returned.');
    }
    await client.removeItem(listId, removedItem.shoppingItemId);

    await expect(client.getShoppingList(listId)).resolves.toMatchObject({
      products: [{ name: retainedProduct.name }],
    });
  });

  it('counts an active checked row once and ignores a removed row', async () => {
    // Arrange
    const { client, listId, token } =
      await createShoppingList('Integration Count');
    await client.addItemsToList(listId, await getMarketProducts(token, 2));
    const [active, removed] = (await client.getShoppingList(listId)).products;
    const packageCount = 4;
    await client.updateItem(listId, active.shoppingItemId, {
      amount: packageCount,
      checked: true,
    });
    await client.removeItem(listId, removed.shoppingItemId);

    // Act
    const summaries = await client.getShoppingListSummaries();

    // Assert
    expect(summaries).toContainEqual(
      expect.objectContaining({ id: listId, itemCount: 1 }),
    );
  });

  it('checks out checked items and clears their checked state', async () => {
    const { client, listId, token } = await createShoppingList(
      'Integration Checkout',
    );
    const products = await getMarketProducts(token, 2);
    await client.addItemsToList(listId, products);
    const [item, uncheckedItem] = (await client.getShoppingList(listId))
      .products;
    await client.updateItem(listId, item.shoppingItemId, {
      amount: 3,
      checked: true,
    });

    await expect(client.checkoutShoppingList(listId)).resolves.toEqual(
      expect.any(String),
    );

    await expect(client.getShoppingList(listId)).resolves.toMatchObject({
      id: listId,
      products: expect.arrayContaining([
        { ...item, amount: 3, checked: false },
        uncheckedItem,
      ]),
    });
    await expect(client.checkoutShoppingList(listId)).rejects.toMatchObject({
      code: 'Checkout.Empty',
      status: 409,
    });
  });
});
