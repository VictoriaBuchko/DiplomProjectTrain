document.addEventListener('DOMContentLoaded', function () {
    const form = document.getElementById('createClientForm');
    const password = document.getElementById('password');
    const confirmPassword = document.getElementById('confirmPassword');
    const paymentType = document.getElementById('paymentType');
    const cardContainer = document.getElementById('cardContainer');
    const ibanContainer = document.getElementById('ibanContainer');
    const cardNumber = document.getElementById('cardNumber');
    const cardMonth = document.getElementById('cardMonth');
    const cardYear = document.getElementById('cardYear');
    const ibanField = document.getElementById('ibanField');
    const hiddenPaymentInfo = document.getElementById('hiddenPaymentInfo');

    // ─── ПОКАЗ/СХОВАННЯ ПАРОЛЯ ────────────────────────────────────────────────
    document.querySelectorAll('.toggle-password-btn').forEach(btn => {
        btn.addEventListener('click', function (e) {
            e.preventDefault();
            const targetId = this.dataset.target;
            const field = document.getElementById(targetId);
            const icon = this.querySelector('i');
            if (!field || !icon) return;
            const isPassword = field.type === 'password';
            field.type = isPassword ? 'text' : 'password';
            icon.className = isPassword ? 'bi bi-eye-slash' : 'bi bi-eye';
        });
    });

    // ─── ПЛАТІЖНА ІНФОРМАЦІЯ ──────────────────────────────────────────────────
    paymentType.addEventListener('change', function () {
        cardContainer.style.display = 'none';
        ibanContainer.style.display = 'none';
        cardNumber.required = false;
        cardMonth.required = false;
        cardYear.required = false;
        ibanField.required = false;

        if (this.value === 'card') {
            cardContainer.style.display = 'block';
        } else if (this.value === 'iban') {
            ibanContainer.style.display = 'block';
        }
    });

    // Форматування номера карти
    cardNumber.addEventListener('input', function () {
        let value = this.value.replace(/\D/g, '').substring(0, 16);
        this.value = value.replace(/(.{4})/g, '$1 ').trim();
    });

    // Форматування місяця
    cardMonth.addEventListener('input', function () {
        let value = this.value.replace(/\D/g, '');
        if (value.length >= 1 && parseInt(value) > 12) value = '12';
        this.value = value.substring(0, 2);
    });

    // Форматування року
    cardYear.addEventListener('input', function () {
        this.value = this.value.replace(/\D/g, '').substring(0, 2);
    });

    // Форматування IBAN
    ibanField.addEventListener('input', function () {
        let value = this.value.replace(/[^A-Z0-9]/gi, '').toUpperCase();
        if (value.length >= 2 && !value.startsWith('UA')) value = 'UA' + value.substring(0, 32);
        this.value = value.replace(/(.{4})/g, '$1 ').trim();
    });

    // ─── САБМІТ ───────────────────────────────────────────────────────────────
    form.addEventListener('submit', function (e) {
        if (password.value !== confirmPassword.value) {
            e.preventDefault();
            alert('Паролі не співпадають. Будь ласка, перевірте.');
            return;
        }

        let paymentInfo = '';

        if (paymentType.value === 'card') {
            const cardNum = cardNumber.value.replace(/\s/g, '');
            const month = cardMonth.value.padStart(2, '0');
            const year = cardYear.value.padStart(2, '0');
            if (cardNum.length === 16 && month && year)
                paymentInfo = `Card: ${cardNumber.value} Valid: ${month}/${year}`;
        } else if (paymentType.value === 'iban') {
            const iban = ibanField.value.replace(/\s/g, '');
            if (iban.length >= 28 && iban.startsWith('UA'))
                paymentInfo = `IBAN: ${iban}`;
        } else if (paymentType.value === 'cash') {
            paymentInfo = 'Cash only';
        }

        hiddenPaymentInfo.value = paymentInfo;
    });
});