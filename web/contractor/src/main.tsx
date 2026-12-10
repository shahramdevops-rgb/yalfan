import '@fontsource-variable/vazirmatn';
import './index.css';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './app/App';
import { catchInstallOffer } from './features/install/install';

// Before anything is drawn: Chrome offers to install the app once, often before React is up (ADR 0053).
catchInstallOffer();

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
