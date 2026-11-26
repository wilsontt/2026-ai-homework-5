// Exact 9-segment hourglass meter reproducing 狀態用量圖.png
const WIDTH_RATIOS = [1.0, 0.67, 0.49, 0.34, 0.25, 0.34, 0.49, 0.67, 1.0];
const BAR_COLORS = [
  "#18B852", // 0: bottom vibrant green
  "#4EC457", // 1: medium green
  "#92C95A", // 2: yellow-green
  "#C9C84A", // 3: olive-yellow
  "#F7B93A", // 4: center amber-yellow
  "#F58B33", // 5: orange
  "#F26D32", // 6: red-orange
  "#EE5B35", // 7: deep red-orange
  "#EB4D3D"  // 8: top vivid red
];
const INACTIVE_COLOR = "#535353";

function getLitCount(percentage) {
  const clamped = Math.max(0, Math.min(100, Number(percentage) || 0));
  if (clamped < 0.5) return 0;
  return Math.min(9, Math.max(1, Math.round((clamped / 100) * 9)));
}

function getAccentColor(percentage) {
  const lit = getLitCount(percentage);
  if (lit === 0) return "#b8bcc4";
  return BAR_COLORS[lit - 1];
}

function renderHourglassSvg(percentage, width = 48, height = 64) {
  const lit = getLitCount(percentage);
  const barH = Math.max(2.2, height * 0.068);
  const padX = 2;
  const usableW = width - padX * 2;
  const gap = (height - barH * 9) / 8;

  let rects = "";
  // Index 8 at top (row 0) down to index 0 at bottom (row 8)
  for (let row = 0; row < 9; row++) {
    const idx = 8 - row;
    const isLit = idx < lit;
    const fill = isLit ? BAR_COLORS[idx] : INACTIVE_COLOR;
    const w = usableW * WIDTH_RATIOS[idx];
    const x = (width - w) / 2;
    const y = row * (barH + gap);
    const rx = barH / 2;
    const glow = isLit ? `style="filter: drop-shadow(0 0 2.5px ${fill}88);"` : "";
    rects += `<rect x="${x.toFixed(2)}" y="${y.toFixed(2)}" width="${w.toFixed(2)}" height="${barH.toFixed(2)}" rx="${rx.toFixed(2)}" fill="${fill}" ${glow} />`;
  }

  return `<svg width="${width}" height="${height}" viewBox="0 0 ${width} ${height}" xmlns="http://www.w3.org/2000/svg">${rects}</svg>`;
}

function formatGigabytes(bytes) {
  const gb = bytes / 1073741824;
  if (gb >= 1000) return `${(gb / 1024).toFixed(2)} TB`;
  return `${gb.toFixed(1)} GB`;
}

function formatSpeed(bps) {
  if (bps >= 1048576) return `${(bps / 1048576).toFixed(1)} MB/s`;
  if (bps >= 1024) return `${Math.round(bps / 1024)} KB/s`;
  return `${Math.round(bps)} B/s`;
}

function splitSpeed(bps) {
  if (bps >= 1048576) return [(bps / 1048576).toFixed(1), "MB/s"];
  if (bps >= 1024) return [String(Math.round(bps / 1024)), "KB/s"];
  return [String(Math.round(bps)), "B/s"];
}

let pollTimer = null;
let selectedDrive = "";
let scaleMbps = 100;
let intervalMs = 1000;

const el = {
  brandIcon: document.getElementById("brand-icon"),
  hostInfo: document.getElementById("host-info"),
  statusDot: document.getElementById("status-dot"),
  statusText: document.getElementById("status-text"),

  meterCpu: document.getElementById("meter-cpu"),
  cpuCores: document.getElementById("cpu-cores"),
  cpuValue: document.getElementById("cpu-value"),
  cpuDetail1: document.getElementById("cpu-detail-1"),
  cpuDetail2: document.getElementById("cpu-detail-2"),

  meterRam: document.getElementById("meter-ram"),
  ramValue: document.getElementById("ram-value"),
  ramDetail1: document.getElementById("ram-detail-1"),
  ramDetail2: document.getElementById("ram-detail-2"),

  meterHdd: document.getElementById("meter-hdd"),
  driveSelect: document.getElementById("drive-select"),
  hddValue: document.getElementById("hdd-value"),
  hddDetail1: document.getElementById("hdd-detail-1"),
  hddDetail2: document.getElementById("hdd-detail-2"),

  meterNet: document.getElementById("meter-net"),
  netIface: document.getElementById("net-iface"),
  netValue: document.getElementById("net-value"),
  netUnit: document.getElementById("net-unit"),
  netBadge: document.getElementById("net-badge"),
  netDetail1: document.getElementById("net-detail-1"),
  netDetail2: document.getElementById("net-detail-2"),

  intervalSelect: document.getElementById("interval-select"),
  scaleSelect: document.getElementById("scale-select")
};

function syncDriveOptions(drives, currentDrive) {
  if (!Array.isArray(drives) || drives.length === 0) return;
  const existing = Array.from(el.driveSelect.options).map((o) => o.value);
  if (existing.join("|") !== drives.join("|")) {
    el.driveSelect.innerHTML = drives
      .map((d) => `<option value="${d}">${d}</option>`)
      .join("");
  }
  if (currentDrive && el.driveSelect.value !== currentDrive) {
    el.driveSelect.value = currentDrive;
  }
}

async function fetchMetrics() {
  try {
    const params = new URLSearchParams({ scaleMbps: String(scaleMbps) });
    if (selectedDrive) params.set("drive", selectedDrive);

    const res = await fetch(`/api/metrics?${params.toString()}`, { cache: "no-store" });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    const data = await res.json();

    el.statusDot.classList.remove("error");
    el.statusText.textContent = "即時監控";
    el.hostInfo.textContent = `${data.hostname} · ${data.osDescription}`;

    const peakPct = Math.max(data.cpu.usagePercent, data.memory.usagePercent);
    el.brandIcon.innerHTML = renderHourglassSvg(peakPct, 16, 20);

    // CPU
    el.meterCpu.innerHTML = renderHourglassSvg(data.cpu.usagePercent);
    el.cpuCores.textContent = `${data.cpu.coreCount} Cores`;
    el.cpuValue.textContent = Math.round(data.cpu.usagePercent);
    el.cpuValue.style.color = getAccentColor(data.cpu.usagePercent);
    el.cpuDetail1.textContent = `User ${data.cpu.userPercent.toFixed(1)}%`;
    el.cpuDetail2.textContent = `Sys ${data.cpu.systemPercent.toFixed(1)}%`;

    // RAM
    el.meterRam.innerHTML = renderHourglassSvg(data.memory.usagePercent);
    el.ramValue.textContent = Math.round(data.memory.usagePercent);
    el.ramValue.style.color = getAccentColor(data.memory.usagePercent);
    el.ramDetail1.textContent = `Used ${formatGigabytes(data.memory.usedBytes)}`;
    el.ramDetail2.textContent = `Total ${formatGigabytes(data.memory.totalBytes)}`;

    // HDD
    syncDriveOptions(data.disk.availableDrives, data.disk.driveName);
    el.meterHdd.innerHTML = renderHourglassSvg(data.disk.usagePercent);
    el.hddValue.textContent = Math.round(data.disk.usagePercent);
    el.hddValue.style.color = getAccentColor(data.disk.usagePercent);
    el.hddDetail1.textContent = `Used ${formatGigabytes(data.disk.usedBytes)}`;
    el.hddDetail2.textContent = `Free ${formatGigabytes(data.disk.freeBytes)}`;

    // Network
    const [netNum, netUnit] = splitSpeed(data.network.totalBytesPerSec);
    el.meterNet.innerHTML = renderHourglassSvg(data.network.usagePercent);
    el.netIface.textContent = `${data.network.interfaceName} · ${data.network.scaleMbps}M`;
    el.netValue.textContent = netNum;
    el.netUnit.textContent = netUnit;
    el.netValue.style.color = getAccentColor(data.network.usagePercent);
    el.netBadge.textContent = `${Math.round(data.network.usagePercent)}%`;
    el.netDetail1.textContent = `↓ ${formatSpeed(data.network.downloadBytesPerSec)}`;
    el.netDetail2.textContent = `↑ ${formatSpeed(data.network.uploadBytesPerSec)}`;
  } catch (err) {
    el.statusDot.classList.add("error");
    el.statusText.textContent = "連線中斷";
  }
}

function restartPolling() {
  if (pollTimer) clearInterval(pollTimer);
  fetchMetrics();
  pollTimer = setInterval(fetchMetrics, intervalMs);
}

el.driveSelect.addEventListener("change", () => {
  selectedDrive = el.driveSelect.value;
  fetchMetrics();
});

el.intervalSelect.addEventListener("change", () => {
  intervalMs = Number(el.intervalSelect.value) || 1000;
  restartPolling();
});

el.scaleSelect.addEventListener("change", () => {
  scaleMbps = Number(el.scaleSelect.value) || 100;
  fetchMetrics();
});

restartPolling();
