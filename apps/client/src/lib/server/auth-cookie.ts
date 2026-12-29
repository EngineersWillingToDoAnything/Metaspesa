import 'server-only';

import { cookies } from 'next/headers';
import { cache } from 'react';

export const getAuthToken = cache(async () => {
  const cookieStore = await cookies();
  return cookieStore.get('metaspesa_session')?.value ?? '';
});
