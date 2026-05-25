let currentSearchResults = [];

// ─── ПОШУК КВИТКІВ ────────────────────────────────────────────────────────────
function searchTickets() {
    const query = document.getElementById('clientSearchInput').value.trim();

    if (query.length < 2) {
        showErrorToast('Введіть мінімум 2 символи для пошуку');
        return;
    }

    const resultsDiv = document.getElementById('searchResults');
    resultsDiv.innerHTML = '<div class="text-center py-4"><div class="spinner-border text-primary" role="status"></div><p class="mt-2">Пошук квитків...</p></div>';

    fetch(`/Manager/SearchTicketsByClient?clientQuery=${encodeURIComponent(query)}`)
        .then(response => response.json())
        .then(tickets => {
            if (tickets.error) {
                resultsDiv.innerHTML = '<div class="alert alert-danger">Помилка пошуку</div>';
                return;
            }
            currentSearchResults = tickets;
            displayTickets(tickets);
        })
        .catch(() => {
            resultsDiv.innerHTML = '<div class="alert alert-danger">Помилка при пошуку квитків</div>';
        });
}

// ─── ПОШУК ЗА НОМЕРОМ КВИТКА ─────────────────────────────────────────────────

function searchByTicketId() {
    const ticketId = document.getElementById('ticketIdInput').value.trim();

    if (!ticketId) {
        showErrorToast('Введіть номер квитка');
        return;
    }

    const resultsDiv = document.getElementById('searchResults');
    resultsDiv.innerHTML = '<div class="text-center py-4"><div class="spinner-border text-primary" role="status"></div><p class="mt-2">Пошук квитка...</p></div>';

    fetch(`/Manager/SearchTicketById?ticketId=${ticketId}`)
        .then(response => response.json())
        .then(tickets => {
            if (tickets.error) {
                resultsDiv.innerHTML = '<div class="alert alert-danger">Помилка пошуку</div>';
                return;
            }
            currentSearchResults = tickets;
            displayTickets(tickets);
        })
        .catch(() => {
            resultsDiv.innerHTML = '<div class="alert alert-danger">Помилка при пошуку</div>';
        });
}

// ─── ВІДОБРАЖЕННЯ КВИТКІВ ─────────────────────────────────────────────────────
function displayTickets(tickets) {
    const resultsDiv = document.getElementById('searchResults');

    if (tickets.length === 0) {
        resultsDiv.innerHTML = '<div class="alert alert-info">Квитків не знайдено</div>';
        return;
    }

    let html = '';
    tickets.forEach(ticket => {
        const statusClass = ticket.status === 'paid' ? 'status-paid' : 'status-booked';
        const statusText = ticket.status === 'paid' ? 'Оплачено' : 'Заброньовано';
        const travelDate = new Date(ticket.travel_date);
        const isPastDate = travelDate <= new Date();

        html += `
            <div class="ticket-card p-3 mb-3">
                <div class="row align-items-center">
                    <div class="col-md-8">
                        <div class="d-flex justify-content-between align-items-start mb-2">
                            <h6 class="mb-0">Квиток #${ticket.ticket_id}</h6>
                            <span class="ticket-status ${statusClass}">${statusText}</span>
                        </div>
                        <div class="mb-2">
                            <strong>Клієнт:</strong> ${ticket.client_full_name} (${ticket.client_login})
                        </div>
                        <div class="row">
                            <div class="col-sm-6">
                                <small class="text-muted">
                                    <strong>Поїзд:</strong> №${ticket.train_number}<br>
                                    <strong>Маршрут:</strong> ${ticket.from_station} → ${ticket.to_station}<br>
                                    <strong>Дата:</strong> ${travelDate.toLocaleDateString('uk-UA')}
                                </small>
                            </div>
                            <div class="col-sm-6">
                                <small class="text-muted">
                                    <strong>Місце:</strong> ${ticket.seat_number} (Вагон ${ticket.carriage_number}, ${ticket.carriage_type})<br>
                                    <strong>Вартість:</strong> ${ticket.total_price} грн<br>
                                    <strong>Забронював:</strong> ${new Date(ticket.booking_date).toLocaleDateString('uk-UA')}
                                </small>
                            </div>
                        </div>
                    </div>
                    <div class="col-md-4 text-end">
                        ${isPastDate
                ? '<span class="badge bg-secondary">Неможливо скасувати</span>'
                : `<button type="button" class="btn btn-danger btn-sm"
                            onclick="openCancelModal(${ticket.ticket_id}, '${ticket.client_full_name}', '${ticket.from_station}', '${ticket.to_station}')">
                            <i class="bi bi-x-circle"></i> Скасувати
                       </button>`
            }
                    </div>
                </div>
            </div>`;
    });

    resultsDiv.innerHTML = html;
}

// ─── МОДАЛЬНЕ ВІКНО СКАСУВАННЯ ────────────────────────────────────────────────
function openCancelModal(ticketId, clientName, fromStation, toStation) {
    document.getElementById('cancelTicketId').textContent = ticketId;
    document.getElementById('cancelClientName').textContent = clientName;
    document.getElementById('cancelRoute').textContent = `${fromStation} → ${toStation}`;
    document.getElementById('confirmCancelBtn').dataset.ticketId = ticketId;
    new bootstrap.Modal(document.getElementById('cancelModal')).show();
}

function executeCancelTicket(ticketId) {
    fetch('/Manager/CancelTicket', {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
        body: `ticketId=${ticketId}`
    })
        .then(response => response.json())
        .then(result => {
            if (result.success) {
                showSuccessToast(result.message || 'Квиток успішно скасовано');
                setTimeout(() => searchTickets(), 2000);
            } else {
                showErrorToast(result.message || 'Помилка при скасуванні');
            }
        })
        .catch(() => showErrorToast('Помилка при скасуванні квитка'));
}

// ─── TOAST ПОВІДОМЛЕННЯ ───────────────────────────────────────────────────────
function showSuccessToast(message) {
    const toast = document.getElementById('liveToast');
    const toastBody = document.getElementById('toastBody');
    toast.className = 'toast align-items-center text-white bg-success border-0';
    toastBody.textContent = message;
    new bootstrap.Toast(toast, { delay: 3000 }).show();
}

function showErrorToast(message) {
    const toast = document.getElementById('liveToast');
    const toastBody = document.getElementById('toastBody');
    toast.className = 'toast align-items-center text-white bg-danger border-0';
    toastBody.textContent = message;
    new bootstrap.Toast(toast, { delay: 4000 }).show();
}

// ─── СЛУХАЧІ ПОДІЙ ───────────────────────────────────────────────────────────
document.addEventListener('DOMContentLoaded', function () {
    document.getElementById('clientSearchInput').addEventListener('keypress', function (e) {
        if (e.key === 'Enter') searchTickets();
    });

    document.getElementById('ticketIdInput').addEventListener('keypress', function (e) {
        if (e.key === 'Enter') searchByTicketId();
    });

    document.getElementById('confirmCancelBtn').addEventListener('click', function () {
        const ticketId = parseInt(this.dataset.ticketId);
        bootstrap.Modal.getInstance(document.getElementById('cancelModal')).hide();
        executeCancelTicket(ticketId);
    });
});