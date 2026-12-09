import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

describe('routes', () => {
  it.each([
    ['/', 'Dein Personal Training – bald online'],
    ['/trainer', 'Übersicht'],
    ['/client', 'Mein Bereich'],
    ['/does-not-exist', 'Seite nicht gefunden'],
  ])('renders the page for %s inside its layout', async (route, heading) => {
    if (route === '/client') signInAs('Client');
    else signInAs('Trainer');
    renderApp(route);

    expect(await screen.findByRole('heading', { level: 1, name: heading })).toBeInTheDocument();
    expect(screen.getByRole('banner')).toHaveTextContent('CoachDili');
    expect(screen.getByRole('main')).toBeInTheDocument();
  });

  it('shows the trainer navigation with the current page marked', async () => {
    signInAs('Trainer');
    renderApp('/trainer');

    const navigation = await screen.findByRole('navigation', { name: 'Hauptnavigation' });
    expect(navigation).toContainElement(screen.getByRole('link', { name: 'Übersicht' }));
    expect(screen.getByRole('link', { name: 'Übersicht' })).toHaveAttribute('aria-current', 'page');
    expect(document.documentElement).toHaveAttribute('data-area', 'trainer');
  });

  it('offers the secondary navigation and the account actions under "More" on phones', async () => {
    server.use(
      http.get('/api/trainer/orders', () =>
        HttpResponse.json({ items: [], page: 1, pageSize: 25, totalCount: 0 }),
      ),
    );
    signInAs('Trainer');
    const { user } = renderApp('/trainer');

    await user.click(await screen.findByRole('button', { name: 'Mehr' }));
    const sheet = screen.getByRole('dialog', { name: 'Mehr' });
    expect(within(sheet).getByRole('button', { name: 'Abmelden' })).toBeInTheDocument();
    expect(within(sheet).queryByRole('link', { name: 'Kalender' })).not.toBeInTheDocument();
    await user.click(within(sheet).getByRole('link', { name: 'Bestellungen' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Online-Bestellungen' }),
    ).toBeVisible();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('shows the coming-soon page with the studio photo and a sign-in link', async () => {
    renderApp('/');

    expect(await screen.findByText('Bald verfügbar')).toBeInTheDocument();
    expect(
      screen.getByRole('img', {
        name: 'Training im Studio: Eine Trainerin erklärt einer Gruppe eine Übung.',
      }),
    ).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Anmelden' })).toHaveAttribute('href', '/login');
  });

  it('navigates from the not-found page back to the home page', async () => {
    const { user } = renderApp('/missing');

    await user.click(await screen.findByRole('link', { name: 'Zur Startseite' }));

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: 'Dein Personal Training – bald online',
      }),
    ).toBeInTheDocument();
  });
});
