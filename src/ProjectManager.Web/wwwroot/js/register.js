"use strict";

const password = document.getElementById("Password");
const confirmation = document.getElementById("ConfirmPassword");

function checkConfirmation() {
    confirmation.setCustomValidity(
        confirmation.value && confirmation.value !== password.value ? "Паролі не збігаються." : ""
    );
}

if (password && confirmation) {
    password.addEventListener("input", checkConfirmation);
    confirmation.addEventListener("input", checkConfirmation);
    confirmation.form?.addEventListener("submit", event => {
        checkConfirmation();
        if (!confirmation.reportValidity()) event.preventDefault();
    });
}
