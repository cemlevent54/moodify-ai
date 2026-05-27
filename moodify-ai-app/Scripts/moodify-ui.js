/**
 * Shared UI helpers (confirm modal, etc.) — used by chat.js, playlist-panel.js
 */
(function (global) {
    function escModalText(str) {
        return String(str ?? '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    function showConfirmModal({
        title,
        message,
        confirmLabel = 'Sil',
        cancelLabel = 'İptal',
        danger = true
    } = {}) {
        return new Promise((resolve) => {
            const backdrop = document.createElement('div');
            backdrop.className = 'moodify-modal-backdrop';
            backdrop.setAttribute('role', 'dialog');
            backdrop.setAttribute('aria-modal', 'true');

            const modal = document.createElement('div');
            modal.className = 'moodify-modal';
            modal.innerHTML = `
                <h3>${escModalText(title) || 'Emin misiniz?'}</h3>
                <p>${escModalText(message) || 'Bu işlem geri alınamaz.'}</p>
                <div class="moodify-modal-actions">
                    <button type="button" class="btn cancel">${escModalText(cancelLabel)}</button>
                    <button type="button" class="btn ${danger ? 'danger' : 'primary'} confirm-btn">${escModalText(confirmLabel)}</button>
                </div>
            `;
            backdrop.appendChild(modal);
            document.body.appendChild(backdrop);

            function close(result) {
                backdrop.remove();
                document.removeEventListener('keydown', onKey);
                resolve(result);
            }

            function onKey(e) {
                if (e.key === 'Escape') close(false);
                if (e.key === 'Enter') close(true);
            }

            modal.querySelector('.cancel').addEventListener('click', () => close(false));
            modal.querySelector('.confirm-btn').addEventListener('click', () => close(true));
            backdrop.addEventListener('click', (e) => {
                if (e.target === backdrop) close(false);
            });
            document.addEventListener('keydown', onKey);

            const confirmBtn = modal.querySelector('.confirm-btn');
            if (confirmBtn) confirmBtn.focus();
        });
    }

    global.MoodifyUI = { showConfirmModal };
})(typeof window !== 'undefined' ? window : globalThis);
