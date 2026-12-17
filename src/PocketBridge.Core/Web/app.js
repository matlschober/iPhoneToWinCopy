'use strict';
(() => {
  const storageKey = 'pocket-appearance';
  const preference = window.matchMedia('(prefers-color-scheme: dark)');
  const themeColor = document.querySelector('meta[name="theme-color"]');
  let appearance = 'system';
  try {
    const saved = localStorage.getItem(storageKey);
    if (saved === 'light' || saved === 'dark') appearance = saved;
  } catch { /* The browser may block persistent storage. */ }

  function applyAppearance() {
    const dark = appearance === 'dark' || (appearance === 'system' && preference.matches);
    document.documentElement.dataset.colorScheme = dark ? 'dark' : 'light';
    themeColor.content = dark ? '#151a24' : '#f7f8fc';
  }
  applyAppearance();
  preference.addEventListener('change', applyAppearance);
  document.addEventListener('DOMContentLoaded', () => {
    const select = document.getElementById('appearance');
    select.value = appearance;
    select.addEventListener('change', () => {
      appearance = select.value;
      applyAppearance();
      try { localStorage.setItem(storageKey, appearance); } catch { /* The selection still applies to this page. */ }
    });
  });
})();

document.addEventListener('DOMContentLoaded', () => {
  const $ = id => document.getElementById(id);
  const copy = {
    appearance: ["Darstellung", "Appearance"],
    light: ["Hell", "Light"],
    dark: ["Dunkel", "Dark"],
    language: ["Sprache", "Language"],
    automatic: ["Automatisch", "Automatic"],
    heading: ["An den PC senden", "Send to your PC"],
    receiving: ["Empfang", "Receiver"],
    retry: ["Erneut prüfen", "Check again"],
    sendContent: ["Inhalte senden", "Send content"],
    chooseContent: ["Inhalt auswählen", "Choose content"],
    photos: ["Fotos", "Photos"],
    textAndLinks: ["Text & Links", "Text & links"],
    photoSource: ["Aus Mediathek oder Dateien", "From Photos or Files"],
    clipboardImage: ["Bild aus der Zwischenablage", "Image from the clipboard"],
    pastePlaceholder: ["Lange drücken, dann „Einfügen“", "Touch and hold, then tap Paste"],
    pasteHint: ["Am Computer geht auch Strg+V oder ⌘V.", "On a computer, you can also press Ctrl+V or ⌘V."],
    clearSelection: ["Auswahl leeren", "Clear selection"],
    selectedPhotos: ["Ausgewählte Fotos", "Selected photos"],
    textOrLink: ["Text oder Link", "Text or link"],
    textPlaceholder: ["Hier schreiben oder einfügen", "Type or paste here"],
    progressLabel: ["Übertragungsfortschritt", "Transfer progress"],
    connectionHelp: ["Hilfe zur Verbindung", "Connection help"],
    helpPair: ["Öffne PocketBridge am PC und scanne den QR-Code mit der iPhone-Kamera. Beide Geräte müssen im selben WLAN oder lokalen Netzwerk sein.", "Open PocketBridge on the PC and scan the QR code with your iPhone camera. Both devices must be on the same Wi-Fi or local network."],
    helpShortcut: ["Für den schnellen Zugriff wähle in Safari „Teilen“ und „Zum Home-Bildschirm“. Die Anleitung zum Senden aus anderen Apps findest du in der Desktop-App.", "For quick access, tap Share in Safari, then Add to Home Screen. See the desktop app for instructions on sending from other apps."],
    helpNetwork: ["Die Übertragung bleibt im lokalen Netzwerk. Nutze ein vertrauenswürdiges Netz, da die Verbindung per HTTP unverschlüsselt ist.", "Transfers stay on the local network. Use a trusted network because HTTP is not encrypted."],
    checking: ["Verbindung wird geprüft …", "Checking connection …"],
    send: ["An PC senden", "Send to PC"],
    sending: ["Wird gesendet …", "Sending …"],
    saving: ["Wird am PC gespeichert …", "Saving on the PC …"],
    percent: ["{0} % übertragen", "{0}% transferred"],
    waitForPc: ["Senden ist möglich, sobald der PC empfangsbereit ist.", "You can send once the PC is ready."],
    addContentPhoto: ["Wähle Fotos aus oder füge ein Bild ein.", "Choose photos or paste an image."],
    addContentText: ["Schreibe oder füge einen Text oder Link ein.", "Type or paste text or a link."],
    onePhoto: ["{0} Foto ausgewählt", "{0} photo selected"],
    manyPhotos: ["{0} Fotos ausgewählt", "{0} photos selected"],
    pickPhotos: ["Fotos auswählen", "Choose photos"],
    pickMorePhotos: ["Weitere Fotos auswählen", "Choose more photos"],
    removePhoto: ["Foto {0} entfernen: {1}", "Remove photo {0}: {1}"],
    photoQuota: ["Zu wenig Platz im Eingang: Die Fotos benötigen {0}, frei sind {1}. Entferne Fotos aus der Auswahl oder gib am PC Platz frei.", "Not enough inbox space. The photos need {0} and {1} is free. Remove photos from your selection or free up space on the PC."],
    emptyClipboard: ["Kein Bild in der Zwischenablage. Kopiere das Foto oder verwende die Fotoauswahl.", "There is no image on the clipboard. Copy a photo or use the photo picker."],
    pastedName: ["Eingefuegtes-Foto", "Pasted-photo"],
    photoPasted: ["Bild eingefügt.", "Image pasted."],
    photosPasted: ["{0} Bilder eingefügt.", "{0} images pasted."],
    characters: ["{0} Zeichen", "{0} characters"],
    oneCharacter: ["{0} Zeichen", "{0} character"],
    freeSpace: ["{0} von {1} Empfangsspeicher frei", "{0} of {1} inbox storage free"],
    unpaired: ["Noch nicht verbunden", "Not paired yet"],
    unpairedHelp: ["Öffne PocketBridge am PC und scanne den QR-Code.", "Open PocketBridge on the PC and scan the QR code."],
    expired: ["Verbindung abgelaufen", "Pairing expired"],
    expiredHelp: ["Scanne den aktuellen QR-Code in PocketBridge.", "Scan the current QR code in PocketBridge."],
    paused: ["Empfang am PC pausiert", "Receiving paused on the PC"],
    pausedHelp: ["Wähle am PC „Fortsetzen“. Deine Auswahl bleibt hier geöffnet.", "Choose Resume on the PC. Your selection stays here."],
    connected: ["Verbunden mit {0}", "Connected to {0}"],
    offline: ["PC nicht erreichbar", "PC unreachable"],
    offlineHelp: ["Öffne PocketBridge am PC und prüfe das WLAN.", "Open PocketBridge on the PC and check the Wi-Fi connection."],
    textQuota: ["Zu wenig Platz im Eingang: Der Text benötigt {0}, frei sind {1}. Kürze den Text oder gib am PC Platz frei.", "Not enough inbox space. The text needs {0} and {1} is free. Shorten it or free up space on the PC."],
    unexpectedReply: ["Unerwartete Antwort vom PC.", "Unexpected response from the PC."],
    oneReceived: ["Am PC angekommen. {0} Eintrag im Eingang.", "Received on the PC. {0} item in the inbox."],
    manyReceived: ["Am PC angekommen. {0} Einträge im Eingang.", "Received on the PC. {0} items in the inbox."],
    sendFailed: ["Senden fehlgeschlagen. Bitte erneut versuchen.", "Could not send. Please try again."],
    interrupted: ["Verbindung unterbrochen. Prüfe am PC, ob etwas angekommen ist, bevor du erneut sendest.", "The connection was interrupted. Check the PC inbox before sending again."],
  };
  const connectionCopy = {
    checking: ['checking'],
    unpaired: ['unpaired', 'unpairedHelp'],
    expired: ['expired', 'expiredHelp'],
    paused: ['paused', 'pausedHelp'],
    offline: ['offline', 'offlineHelp'],
    ready: ['connected']
  };
  const languageSelect = $('ui-language');
  languageSelect.value = 'auto';
  try {
    const saved = localStorage.getItem('pocket-ui-language');
    if (saved === 'en' || saved === 'de') languageSelect.value = saved;
  } catch { /* The browser may block persistent storage. */ }
  const browserLanguage = () => /^de(?:-|$)/i.test(navigator.language) ? 'de' : 'en';
  let language = browserLanguage();
  let formatNumber;
  const t = (key, ...args) => copy[key][language === 'de' ? 0 : 1].replace(/\{(\d+)\}/g, (_, index) => args[index] ?? '');
  const translatedAttributes = { label: 'aria-label', placeholder: 'placeholder', paste: 'data-placeholder' };
  const supplied = location.hash.slice(1);
  const hasSuppliedKey = /^[a-f0-9]{48}$/i.test(supplied);
  let stored = '';
  try {
    if (hasSuppliedKey) localStorage.setItem('pocket-key', supplied);
    else stored = localStorage.getItem('pocket-key') || '';
  } catch { /* Private storage may be unavailable. */ }
  const key = hasSuppliedKey ? supplied : stored;
  history.replaceState(null, '', location.pathname);

  const tabs = ['photo', 'text'];
  let mode = 'photo';
  let connectionState = 'checking';
  let computerName = '';
  let checking = false;
  let busy = false;
  let urls = [];
  let selectedFiles = [];
  let limits = null;
  let remainingBytes = 0;
  let message;
  const photoBytes = files => files.reduce((total, file) => total + file.size, 0);
  function sizeLabel(bytes) {
    if (bytes >= 1073741824) return formatNumber.format(bytes / 1073741824) + ' GB';
    if (bytes > 0 && bytes < 104857.6) return '< ' + formatNumber.format(0.1) + ' MB';
    return formatNumber.format(bytes / 1048576) + ' MB';
  }

  function showMessage(kind, text) {
    message = text ? { kind, text } : undefined;
    renderMessage();
  }
  function renderMessage() {
    $('message').className = message?.kind ?? '';
    $('message').textContent = message ? message.text() : '';
  }
  function applyLanguage() {
    const preference = languageSelect.value;
    language = preference === 'de' || preference === 'en' ? preference : browserLanguage();
    formatNumber = new Intl.NumberFormat(language, { maximumFractionDigits: 1 });
    document.documentElement.lang = language;
    document.title = 'PocketBridge · ' + t('heading');
    for (const element of document.querySelectorAll('[data-i18n]')) element.textContent = t(element.dataset.i18n);
    for (const [source, attribute] of Object.entries(translatedAttributes)) {
      for (const element of document.querySelectorAll('[data-i18n-' + source + ']')) {
        element.setAttribute(attribute, t(element.getAttribute('data-i18n-' + source)));
      }
    }
    updateFileLabels();
    updateCharacterCount();
    renderConnection();
    renderMessage();
  }
  function updateButton() {
    const ready = connectionState === 'ready';
    const hasContent = Boolean(mode === 'photo' ? selectedFiles.length : $('text').value.trim());
    $('send').disabled = busy || !ready || !hasContent;
    $('send-label').textContent = t(busy ? 'sending' : 'send');
    const hint = $('send-hint');
    hint.hidden = busy || (ready && hasContent);
    if (!hint.hidden) {
      hint.textContent = t(!ready ? 'waitForPc' : mode === 'photo' ? 'addContentPhoto' : 'addContentText');
    }
  }
  function setMode(next) {
    if (busy || next === mode) return;
    mode = next;
    for (const tab of tabs) {
      $(tab + '-tab').setAttribute('aria-selected', String(tab === mode));
      $(tab + '-tab').tabIndex = tab === mode ? 0 : -1;
      $(tab + '-panel').hidden = tab !== mode;
    }
    showMessage();
    updateButton();
  }
  for (const tab of tabs) {
    $(tab + '-tab').addEventListener('click', () => setMode(tab));
    $(tab + '-tab').addEventListener('keydown', event => {
      if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
      event.preventDefault();
      if (busy) return;
      const next = event.key === 'Home' ? 'photo' : event.key === 'End' ? 'text' : tabs[1 - tabs.indexOf(tab)];
      setMode(next);
      $(next + '-tab').focus();
    });
  }

  function renderFiles(focusIndex) {
    urls.forEach(URL.revokeObjectURL);
    urls = [];
    const previews = $('previews');
    const thumbnails = document.createDocumentFragment();
    selectedFiles.forEach((file, index) => {
      const thumbnail = document.createElement('li');
      thumbnail.className = 'thumbnail';
      const image = document.createElement('img');
      image.alt = file.name;
      image.loading = 'lazy';
      const url = URL.createObjectURL(file);
      urls.push(url);
      image.onerror = () => {
        const placeholder = document.createElement('span');
        placeholder.className = 'file-placeholder';
        placeholder.textContent = file.name;
        image.replaceWith(placeholder);
      };
      image.src = url;
      const remove = document.createElement('button');
      remove.type = 'button';
      remove.className = 'remove-photo';
      remove.dataset.index = index;
      const cross = document.createElement('span');
      cross.setAttribute('aria-hidden', 'true');
      cross.textContent = '×';
      remove.append(cross);
      thumbnail.append(image, remove);
      thumbnails.append(thumbnail);
    });
    previews.replaceChildren(thumbnails);
    updateFileLabels();
    if (focusIndex !== undefined) (previews.querySelectorAll('button')[Math.min(focusIndex, selectedFiles.length - 1)] ?? $('files')).focus();
    showMessage();
    updateButton();
  }
  function updateFileLabels() {
    const count = selectedFiles.length;
    $('selection').hidden = count === 0;
    $('selection-count').textContent = t(count === 1 ? 'onePhoto' : 'manyPhotos', formatNumber.format(count));
    $('selection-size').textContent = sizeLabel(photoBytes(selectedFiles));
    $('picker-label').textContent = t(count ? 'pickMorePhotos' : 'pickPhotos');
    for (const button of $('previews').querySelectorAll('button')) {
      const index = Number(button.dataset.index);
      button.setAttribute('aria-label', t('removePhoto', index + 1, selectedFiles[index].name));
    }
  }
  function validFiles(files) {
    const total = photoBytes(files);
    if (limits && total > remainingBytes) {
      const available = remainingBytes;
      showMessage('error', () => t('photoQuota', sizeLabel(total), sizeLabel(available)));
      return false;
    }
    return true;
  }
  function addFiles(files) {
    if (!files.length) return false;
    const next = [...selectedFiles, ...files];
    if (!validFiles(next)) return false;
    selectedFiles = next;
    renderFiles();
    return true;
  }
  $('files').addEventListener('change', () => {
    addFiles(Array.from($('files').files));
    // Reset so the same photo can be added in a later selection.
    $('files').value = '';
  });
  $('clear-files').addEventListener('click', () => {
    if (busy) return;
    selectedFiles = [];
    renderFiles(0);
  });
  $('previews').addEventListener('click', event => {
    const remove = event.target.closest('.remove-photo');
    if (busy || !remove) return;
    const index = Number(remove.dataset.index);
    selectedFiles.splice(index, 1);
    renderFiles(index);
  });
  document.addEventListener('paste', event => {
    if (mode !== 'photo') return;
    const clipboard = event.clipboardData;
    let images = Array.from(clipboard?.files || []).filter(file => file.type.startsWith('image/'));
    if (!images.length) images = Array.from(clipboard?.items || [])
      .filter(item => item.kind === 'file' && item.type.startsWith('image/'))
      .map(item => item.getAsFile()).filter(Boolean);
    if (!images.length && !$('paste-target').contains(event.target)) return;
    // Never insert clipboard HTML, remote image URLs or text into the editable field.
    event.preventDefault();
    if (busy) return;
    if (!images.length) {
      showMessage('error', () => t('emptyClipboard'));
      return;
    }
    const files = images.map((file, index) => {
      if (file.name && file.name !== 'image.png') return file;
      const extension = ({ 'image/jpeg': 'jpg', 'image/png': 'png', 'image/heic': 'heic', 'image/heif': 'heif', 'image/webp': 'webp', 'image/gif': 'gif', 'image/bmp': 'bmp', 'image/tiff': 'tif' })[file.type] || 'image';
      return new File([file], t('pastedName') + '-' + Date.now() + '-' + (index + 1) + '.' + extension, { type: file.type });
    });
    if (addFiles(files)) {
      $('paste-target').replaceChildren();
      showMessage('', () => t(files.length === 1 ? 'photoPasted' : 'photosPasted', formatNumber.format(files.length)));
    }
  });
  $('paste-target').addEventListener('input', () => $('paste-target').replaceChildren());
  function updateCharacterCount() {
    const count = $('text').value.length;
    $('char-count').textContent = t(count === 1 ? 'oneCharacter' : 'characters', formatNumber.format(count));
  }
  $('text').addEventListener('input', () => {
    updateCharacterCount();
    showMessage();
    updateButton();
  });

  function renderConnection() {
    const [statusKey, helpKey] = connectionCopy[connectionState];
    const status = t(statusKey, computerName);
    const label = $('connection');
    label.closest('.connection').dataset.state = connectionState;
    if (label.textContent !== status) label.textContent = status;
    $('limits-hint').hidden = !limits;
    if (limits) $('limits-hint').textContent = t('freeSpace', sizeLabel(remainingBytes), sizeLabel(limits.maxInboxBytes));
    $('pairing-help').textContent = helpKey ? t(helpKey) : '';
    $('pairing-help').hidden = !helpKey;
    $('retry-connection').hidden = connectionState !== 'offline' && connectionState !== 'paused';
    updateButton();
  }
  function setConnection(state) {
    connectionState = state;
    renderConnection();
  }
  async function checkConnection() {
    if (checking) return;
    if (!key) {
      setConnection('unpaired');
      return;
    }
    checking = true;
    $('retry-connection').disabled = true;
    try {
      const response = await fetch('/api/status', {
        headers: { 'X-Pocket-Key': key, 'Accept-Language': language },
        signal: AbortSignal.timeout(5000)
      });
      if (response.status === 401 || response.status === 403) {
        limits = null;
        setConnection('expired');
        return;
      }
      if (!response.ok) throw new Error('Status nicht verfügbar');
      const data = await response.json();
      limits = data.limits;
      remainingBytes = data.remainingBytes ?? 0;
      if (!limits) throw new Error('Empfangsspeicher nicht verfügbar');
      computerName = data.name;
      setConnection(data.paused ? 'paused' : 'ready');
    } catch {
      limits = null;
      setConnection('offline');
    } finally {
      checking = false;
      $('retry-connection').disabled = false;
    }
  }
  $('retry-connection').addEventListener('click', checkConnection);

  function setSending(value) {
    busy = value;
    $('files').disabled = value;
    $('clear-files').disabled = value;
    $('text').readOnly = value;
    languageSelect.disabled = value;
    for (const remove of $('previews').querySelectorAll('button')) remove.disabled = value;
    for (const tab of tabs) $(tab + '-tab').setAttribute('aria-disabled', String(value));
    $('paste-target').contentEditable = String(!value);
    if (value) $('paste-target').setAttribute('aria-disabled', 'true');
    else $('paste-target').removeAttribute('aria-disabled');
    $('progress').hidden = !value;
    updateButton();
  }
  $('send-form').addEventListener('submit', event => {
    event.preventDefault();
    if (busy || connectionState !== 'ready') return;
    const body = new FormData();
    if (mode === 'photo') {
      if (!selectedFiles.length || !validFiles(selectedFiles)) return;
      selectedFiles.forEach(file => body.append('files', file));
    } else {
      const text = $('text').value;
      if (!text.trim()) return;
      const bytes = new TextEncoder().encode(text).length;
      if (bytes > remainingBytes) {
        const available = remainingBytes;
        showMessage('error', () => t('textQuota', sizeLabel(bytes), sizeLabel(available)));
        return;
      }
      body.append('text', text);
    }
    showMessage();
    const progress = $('progress').querySelector('progress');
    progress.removeAttribute('value');
    $('progress-label').textContent = t('sending');
    setSending(true);

    const xhr = new XMLHttpRequest();
    xhr.open('POST', '/api/receive');
    xhr.timeout = 180000;
    xhr.setRequestHeader('X-Pocket-Key', key);
    const requestLanguage = language;
    xhr.setRequestHeader('Accept-Language', requestLanguage);
    xhr.upload.onprogress = event => {
      if (!event.lengthComputable) return;
      const percent = Math.round(event.loaded / event.total * 100);
      if (percent === 100) progress.removeAttribute('value');
      else progress.value = percent;
      $('progress-label').textContent = percent === 100 ? t('saving') : t('percent', percent);
    };
    xhr.onload = () => {
      let data;
      try { data = JSON.parse(xhr.responseText); }
      catch { showMessage('error', () => t('unexpectedReply')); return; }
      if (xhr.status >= 200 && xhr.status < 300 && !data.error) {
        if (mode === 'photo') {
          selectedFiles = [];
          renderFiles();
        } else {
          $('text').value = '';
          updateCharacterCount();
        }
        showMessage('success', () => t(data.received === 1 ? 'oneReceived' : 'manyReceived', formatNumber.format(data.received)));
      } else showMessage('error', () => (language === requestLanguage && data.error) || t('sendFailed'));
    };
    xhr.onerror = xhr.ontimeout = () => showMessage('error', () => t('interrupted'));
    xhr.onloadend = () => {
      setSending(false);
      if (languageSelect.value === 'auto' && browserLanguage() !== language) applyLanguage();
      checkConnection();
    };
    xhr.send(body);
  });
  languageSelect.addEventListener('change', () => {
    try { localStorage.setItem('pocket-ui-language', languageSelect.value); } catch { /* The selection still applies to this page. */ }
    applyLanguage();
  });
  window.addEventListener('languagechange', () => { if (languageSelect.value === 'auto' && !busy) applyLanguage(); });
  applyLanguage();
  checkConnection();
  setInterval(() => { if (!busy && !document.hidden) checkConnection(); }, 10000);
  document.addEventListener('visibilitychange', () => { if (!document.hidden && !busy) checkConnection(); });
});
