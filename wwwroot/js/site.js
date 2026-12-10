'use strict';
const money = value => new Intl.NumberFormat('ru-RU', {maximumFractionDigits:0}).format(value) + ' ₽';
document.querySelectorAll('[data-pricing]').forEach(form => {
  const update = () => {
    const weight = form.querySelector('[name="weightGrams"]:checked') || form.querySelector('[name="Form.WeightGrams"]');
    const filling = form.querySelector('[name="fillingId"]:checked') || form.querySelector('[name="Form.FillingId"] option:checked');
    const grams = Number(weight?.value || 2000);
    const total = Math.round((Number(form.dataset.price) + Number(filling?.dataset.extra || 0)) * grams / 1000);
    form.querySelectorAll('[data-total]').forEach(el => {el.textContent = money(total);});
    form.querySelectorAll('[data-weight]').forEach(el => {el.textContent = new Intl.NumberFormat('ru-RU').format(grams/1000) + (form.dataset.unit === 'шт.' ? ' шт.' : ' кг');});
  };
  form.addEventListener('change', update); update();
});
document.querySelectorAll('form[data-confirm]').forEach(form => form.addEventListener('submit', event => {if (!window.confirm(form.dataset.confirm)) event.preventDefault();}));
document.querySelectorAll('form[method="post"]').forEach(form => form.addEventListener('submit', () => {
  if (!form.checkValidity()) return;
  const submit = form.querySelector('button:not([type="button"])');
  if (submit) {setTimeout(() => {submit.disabled = true;}, 0);setTimeout(() => {submit.disabled = false;}, 6000);}
}));
const photoInput = document.querySelector('[data-photo-input]');
photoInput?.addEventListener('change', () => {const file=photoInput.files?.[0];if(!file)return;if(file.size>2_000_000){photoInput.setCustomValidity('Размер фотографии — до 2 МБ');photoInput.reportValidity();return;}photoInput.setCustomValidity('');const reader=new FileReader();reader.onload=()=>{document.querySelector('[data-photo-preview]').src=reader.result;};reader.readAsDataURL(file);});
