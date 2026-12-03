import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import '@/shared/i18n/i18n';
import '@/shared/ui/global.css';
import { App } from '@/app/App';

const root = document.getElementById('root');
if (root === null) {
  throw new Error('Root element #root not found.');
}

createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
