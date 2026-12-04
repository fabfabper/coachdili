import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';

describe('routes', () => {
  it.each([
    ['/', 'Willkommen bei CoachDili'],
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
    expect(navigation).toContainElement(screen.getByRole('link', { name: 'Trainer-Bereich' }));
    expect(screen.getByRole('link', { name: 'Trainer-Bereich' })).toHaveAttribute(
      'aria-current',
      'page',
    );
  });

  it('navigates from the not-found page back to the home page', async () => {
    const { user } = renderApp('/missing');

    await user.click(await screen.findByRole('link', { name: 'Zur Startseite' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Willkommen bei CoachDili' }),
    ).toBeInTheDocument();
  });
});
