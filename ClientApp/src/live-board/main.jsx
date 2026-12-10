// Canlı maç panosu adacığı. Sayfada data-island="live-board" olan her öğeye bağlanır.
import { createRoot } from 'react-dom/client';
import LiveBoard from './LiveBoard.jsx';

document.querySelectorAll('[data-island="live-board"]').forEach(el => {
    const props = {
        initialGame: el.dataset.game || '',
        compact: el.dataset.compact === 'true',
    };
    el.replaceChildren();
    createRoot(el).render(<LiveBoard {...props} />);
});
