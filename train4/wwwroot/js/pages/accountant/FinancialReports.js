let currentReportData = null;

// Инициализация при загрузке страницы
document.addEventListener('DOMContentLoaded', function () {
    // Устанавливаем даты по умолчанию (текущий месяц)
    setQuickPeriod('month');
});

function setQuickPeriod(period) {
    const today = new Date();
    let startDate, endDate;

    switch (period) {
        case 'today':
            startDate = endDate = today;
            break;
        case 'week':
            startDate = new Date(today.setDate(today.getDate() - today.getDay()));
            endDate = new Date();
            break;
        case 'month':
            startDate = new Date(today.getFullYear(), today.getMonth(), 1);
            endDate = new Date();
            break;
        case 'quarter':
            const quarter = Math.floor((today.getMonth() / 3));
            startDate = new Date(today.getFullYear(), quarter * 3, 1);
            endDate = new Date();
            break;
        case 'year':
            startDate = new Date(today.getFullYear(), 0, 1);
            endDate = new Date();
            break;
    }

    document.getElementById('startDate').value = startDate.toISOString().split('T')[0];
    document.getElementById('endDate').value = endDate.toISOString().split('T')[0];
}

async function generateReport() {
    const startDate = document.getElementById('startDate').value;
    const endDate = document.getElementById('endDate').value;
    const reportType = document.getElementById('reportType').value;

    if (!startDate || !endDate) {
        showError('Будь ласка, оберіть період для звіту');
        return;
    }

    if (new Date(startDate) > new Date(endDate)) {
        showError('Дата початку не може бути пізніше дати кінця');
        return;
    }

    try {
        // Получаем основной отчет
        const reportResponse = await fetch('/Accountant/GetFinancialReport?startDate=' + startDate + '&endDate=' + endDate + '&reportType=' + reportType);
        const reportData = await reportResponse.json();

        if (reportData.error) {
            throw new Error(reportData.error);
        }

        currentReportData = reportData;

        // Отображаем основную статистику
        displaySummaryStats(reportData.summary);

        // Получаем и отображаем дневную статистику
        const dailyResponse = await fetch('/Accountant/GetDailyStatistics?startDate=' + startDate + '&endDate=' + endDate);
        const dailyData = await dailyResponse.json();

        if (!dailyData.error) {
            displayDailyTable(dailyData);
        }

        // Отображаем статистику по поездам если есть
        if (reportData.trains) {
            displayTrainsTable(reportData.trains);
            document.getElementById('trainsSection').style.display = 'block';
        } else {
            document.getElementById('trainsSection').style.display = 'none';
        }

        // Показываем секции экспорта
        document.getElementById('exportSection').style.display = 'block';

    } catch (error) {
        showError('Помилка при генерації звіту: ' + error.message);
    }
}

function displaySummaryStats(summary) {
    if (!summary) return;

    document.getElementById('totalTicketsBooked').textContent = summary.total_tickets_booked || 0;
    document.getElementById('totalTicketsPaid').textContent = summary.total_tickets_paid || 0;
    document.getElementById('unpaidTickets').textContent = summary.unpaid_tickets || 0;
    document.getElementById('totalAmountBooked').textContent = (summary.total_amount_booked || 0).toFixed(2);
    document.getElementById('totalAmountPaid').textContent = (summary.total_amount_paid || 0).toFixed(2);
    document.getElementById('unpaidAmount').textContent = (summary.unpaid_amount || 0).toFixed(2);

    document.getElementById('summaryStats').style.display = 'block';
}

function displayTrainsTable(trains) {
    const tbody = document.getElementById('trainsTableBody');
    tbody.innerHTML = '';

    trains.forEach(train => {
        const paymentRate = train.tickets_booked > 0
            ? ((train.tickets_paid / train.tickets_booked) * 100).toFixed(1)
            : 0;

        const efficiency = train.amount_booked > 0
            ? ((train.amount_paid / train.amount_booked) * 100).toFixed(1)
            : 0;

        const row = document.createElement('tr');
        row.innerHTML =
            '<td><strong>№' + train.train_number + '</strong></td>' +
            '<td>' + train.tickets_booked + '</td>' +
            '<td>' + train.amount_booked.toFixed(2) + ' грн</td>' +
            '<td>' + train.tickets_paid + '</td>' +
            '<td class="text-success"><strong>' + train.amount_paid.toFixed(2) + ' грн</strong></td>' +
            '<td>' +
            '<div class="progress" style="height: 20px;">' +
            '<div class="progress-bar bg-success" style="width: ' + paymentRate + '%">' + paymentRate + '%</div>' +
            '</div>' +
            '</td>' +
            '<td>' +
            '<span class="badge ' + (efficiency > 80 ? 'bg-success' : efficiency > 50 ? 'bg-warning' : 'bg-danger') + '">' +
            efficiency + '%' +
            '</span>' +
            '</td>';
        tbody.appendChild(row);
    });
}

function displayDailyTable(dailyData) {
    const tbody = document.getElementById('dailyTableBody');
    tbody.innerHTML = '';

    dailyData.forEach(day => {
        const paymentRate = day.tickets_booked > 0
            ? ((day.tickets_paid / day.tickets_booked) * 100).toFixed(1)
            : 0;

        const row = document.createElement('tr');
        row.innerHTML =
            '<td>' + new Date(day.date).toLocaleDateString('uk-UA') + '</td>' +
            '<td>' + day.tickets_booked + '</td>' +
            '<td>' + day.amount_booked.toFixed(2) + ' грн</td>' +
            '<td>' + day.tickets_paid + '</td>' +
            '<td class="text-success"><strong>' + day.amount_paid.toFixed(2) + ' грн</strong></td>' +
            '<td>' +
            '<div class="progress" style="height: 20px;">' +
            '<div class="progress-bar bg-info" style="width: ' + paymentRate + '%">' + paymentRate + '%</div>' +
            '</div>' +
            '</td>';
        tbody.appendChild(row);
    });

    document.getElementById('dailySection').style.display = 'block';
}

async function exportFullReport(format) {
    const startDate = document.getElementById('startDate').value;
    const endDate = document.getElementById('endDate').value;

    if (!startDate || !endDate) {
        showError('Будь ласка, оберіть період для експорту');
        return;
    }

    try {
        const url = '/Accountant/ExportReport?startDate=' + startDate + '&endDate=' + endDate + '&format=' + format;

        // Создаем скрытую ссылку для скачивания
        const link = document.createElement('a');
        link.href = url;
        link.download = 'financial_report_' + startDate + '_' + endDate + '.' + format;
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);

        showSuccess('Файл звіту завантажено');
    } catch (error) {
        showError('Помилка при експорті звіту');
    }
}

function exportTrainsReport() {
    if (!currentReportData || !currentReportData.trains) {
        showError('Спочатку згенеруйте звіт по поїздам');
        return;
    }

    // Создаем CSV данные
    let csvContent = "data:text/csv;charset=utf-8,";
    csvContent += "№ Поїзда,Квитків заброньовано,Сума бронювань (грн),Квитків оплачено,Сума оплат (грн),Відсоток оплат (%)\n";

    currentReportData.trains.forEach(train => {
        const paymentRate = train.tickets_booked > 0
            ? ((train.tickets_paid / train.tickets_booked) * 100).toFixed(1)
            : 0;

        csvContent += train.train_number + ',' + train.tickets_booked + ',' + train.amount_booked.toFixed(2) + ',' + train.tickets_paid + ',' + train.amount_paid.toFixed(2) + ',' + paymentRate + '\n';
    });

    // Скачиваем файл
    const encodedUri = encodeURI(csvContent);
    const link = document.createElement("a");
    link.setAttribute("href", encodedUri);
    link.setAttribute("download", "trains_report_" + new Date().toISOString().split('T')[0] + ".csv");
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);

    showSuccess('Звіт по поїздам експортовано');
}

function exportDailyReport() {
    // Получаем данные из таблицы
    const table = document.getElementById('dailyTableBody');
    if (!table || table.children.length === 0) {
        showError('Немає даних для експорту');
        return;
    }

    let csvContent = "data:text/csv;charset=utf-8,";
    csvContent += "Дата,Квитків заброньовано,Сума бронювань (грн),Квитків оплачено,Сума оплат (грн)\n";

    Array.from(table.children).forEach(row => {
        const cells = Array.from(row.children);
        const rowData = [
            cells[0].textContent, // дата
            cells[1].textContent, // квитки заброньовано
            cells[2].textContent.replace(' грн', ''), // сума бронювань
            cells[3].textContent, // квитки оплачено
            cells[4].textContent.replace(' грн', '') // сума оплат
        ];
        csvContent += rowData.join(',') + '\n';
    });

    // Скачиваем файл
    const encodedUri = encodeURI(csvContent);
    const link = document.createElement("a");
    link.setAttribute("href", encodedUri);
    link.setAttribute("download", "daily_report_" + new Date().toISOString().split('T')[0] + ".csv");
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);

    showSuccess('Денний звіт експортовано');
}

function showSuccess(message) {
    const alert = document.createElement('div');
    alert.className = 'alert alert-success alert-dismissible fade show position-fixed';
    alert.style.cssText = 'top: 20px; right: 20px; z-index: 9999; min-width: 300px;';
    alert.innerHTML =
        '<i class="bi bi-check-circle"></i> ' + message +
        '<button type="button" class="btn-close" data-bs-dismiss="alert"></button>';
    document.body.appendChild(alert);

    setTimeout(() => {
        if (alert.parentNode) {
            alert.remove();
        }
    }, 4000);
}

function showError(message) {
    const alert = document.createElement('div');
    alert.className = 'alert alert-danger alert-dismissible fade show position-fixed';
    alert.style.cssText = 'top: 20px; right: 20px; z-index: 9999; min-width: 300px;';
    alert.innerHTML =
        '<i class="bi bi-exclamation-triangle"></i> ' + message +
        '<button type="button" class="btn-close" data-bs-dismiss="alert"></button>';
    document.body.appendChild(alert);

    setTimeout(() => {
        if (alert.parentNode) {
            alert.remove();
        }
    }, 5000);
}