import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderApp } from '@/test/renderWithProviders';

describe('LanguageSwitcher', () => {
  it('switches the UI language and remembers the choice', async () => {
    const { user } = renderApp('/');

    await user.selectOptions(await screen.findByLabelText('Sprache'), 'English');

    expect(await screen.findByRole('link', { name: 'Sign in' })).toBeInTheDocument();
    expect(document.documentElement.lang).toBe('en');
    expect(localStorage.getItem('coachdili.language')).toBe('en');
  });
});
