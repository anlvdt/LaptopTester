/**
 * Canvas pattern renderers for display tests.
 * All functions accept a canvas element and render the appropriate test pattern.
 */

export function renderSolidColor(canvas: HTMLCanvasElement, color: string) {
  const ctx = canvas.getContext("2d")!;
  ctx.fillStyle = color;
  ctx.fillRect(0, 0, canvas.width, canvas.height);
}

export function renderGradient(canvas: HTMLCanvasElement) {
  const ctx = canvas.getContext("2d")!;
  const w = canvas.width;
  const h = canvas.height;

  // Horizontal rainbow gradient
  const grad = ctx.createLinearGradient(0, 0, w, 0);
  grad.addColorStop(0, "#FF0000");
  grad.addColorStop(0.17, "#FF7F00");
  grad.addColorStop(0.33, "#FFFF00");
  grad.addColorStop(0.5, "#00FF00");
  grad.addColorStop(0.67, "#0000FF");
  grad.addColorStop(0.83, "#8B00FF");
  grad.addColorStop(1, "#FF0000");
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, w, h / 2);

  // Vertical grayscale gradient
  const gray = ctx.createLinearGradient(0, h / 2, 0, h);
  gray.addColorStop(0, "#000000");
  gray.addColorStop(1, "#FFFFFF");
  ctx.fillStyle = gray;
  ctx.fillRect(0, h / 2, w, h / 2);
}

export function renderCheckerboard(canvas: HTMLCanvasElement, cellSize = 40) {
  const ctx = canvas.getContext("2d")!;
  const w = canvas.width;
  const h = canvas.height;
  ctx.fillStyle = "#000";
  ctx.fillRect(0, 0, w, h);
  ctx.fillStyle = "#FFF";
  for (let y = 0; y < h; y += cellSize) {
    for (let x = 0; x < w; x += cellSize) {
      if (((x / cellSize) + (y / cellSize)) % 2 === 0) {
        ctx.fillRect(x, y, cellSize, cellSize);
      }
    }
  }
}

// Draw a browser-rendered contrast and geometry reference pattern.
export function renderCalibration(canvas: HTMLCanvasElement) {
  const ctx = canvas.getContext("2d")!;
  const w = canvas.width;
  const h = canvas.height;

  // Neutral studio gray background
  ctx.fillStyle = "#1e1e24";
  ctx.fillRect(0, 0, w, h);

  // Technical white alignment grid lines
  ctx.strokeStyle = "rgba(255, 255, 255, 0.045)";
  ctx.lineWidth = 1;
  const gridSize = 40;
  for (let x = 0; x < w; x += gridSize) {
    ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, h); ctx.stroke();
  }
  for (let y = 0; y < h; y += gridSize) {
    ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke();
  }

  // Grayscale stepwedge array (0% to 100% fine levels)
  const steps = [0, 2, 4, 8, 15, 25, 35, 50, 65, 75, 85, 92, 96, 98, 100];
  const barY = h * 0.12;
  const barHeight = h * 0.18;
  const stepWidth = w / steps.length;

  for (let i = 0; i < steps.length; i++) {
    const val = steps[i];
    const colorVal = Math.round((val / 100) * 255);
    ctx.fillStyle = `rgb(${colorVal},${colorVal},${colorVal})`;
    ctx.fillRect(i * stepWidth, barY, stepWidth, barHeight);

    // Dynamic inverse font color for contrast reading
    ctx.fillStyle = val > 50 ? "#000000" : "#FFFFFF";
    ctx.font = "bold 10px 'Be Vietnam Pro', system-ui";
    ctx.textAlign = "center";
    ctx.fillText(`${val}%`, i * stepWidth + stepWidth / 2, barY + barHeight / 2 + 3);
  }

  // Geometric center aspect circles
  const centerX = w / 2;
  const centerY = h / 2 + h * 0.08;
  const radius = Math.min(w, h) * 0.15;

  // Draw alignment crosshairs
  ctx.strokeStyle = "rgba(255, 255, 255, 0.15)";
  ctx.lineWidth = 0.8;
  ctx.beginPath(); ctx.moveTo(centerX - radius * 1.4, centerY); ctx.lineTo(centerX + radius * 1.4, centerY); ctx.stroke();
  ctx.beginPath(); ctx.moveTo(centerX, centerY - radius * 1.4); ctx.lineTo(centerX, centerY + radius * 1.4); ctx.stroke();

  // White geometric outer bounds
  ctx.strokeStyle = "#FFFFFF";
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.arc(centerX, centerY, radius, 0, Math.PI * 2);
  ctx.stroke();

  // Cyan focus inner ring
  ctx.strokeStyle = "#06B6D4";
  ctx.lineWidth = 1.2;
  ctx.beginPath();
  ctx.arc(centerX, centerY, radius * 0.65, 0, Math.PI * 2);
  ctx.stroke();

  // Pink focus core circle
  ctx.strokeStyle = "#EC4899";
  ctx.lineWidth = 0.8;
  ctx.beginPath();
  ctx.arc(centerX, centerY, radius * 0.3, 0, Math.PI * 2);
  ctx.stroke();

  // Reference-pattern labels
  ctx.fillStyle = "#FFFFFF";
  ctx.font = "bold 11px 'Be Vietnam Pro', system-ui";
  ctx.textAlign = "center";
  ctx.fillText("VISUAL REFERENCE MATRIX", centerX, centerY - 6);
  ctx.font = "400 8px 'Be Vietnam Pro', system-ui";
  ctx.fillStyle = "rgba(255, 255, 255, 0.55)";
  ctx.fillText("CIRCLE RATIO 1:1 (PIXEL PERFECT)", centerX, centerY + 8);

  // Bottom RGB Pure Spectrum color bars
  const colorBarHeight = h * 0.045;
  const colorBarY = h * 0.78;
  const colors = [
    { start: "#FF0000", name: "PURE RED", y: colorBarY },
    { start: "#00FF00", name: "PURE GREEN", y: colorBarY + colorBarHeight * 1.2 },
    { start: "#0000FF", name: "PURE BLUE", y: colorBarY + colorBarHeight * 2.4 }
  ];

  const colorBarWidth = w * 0.8;
  const colorBarX = w * 0.1;

  colors.forEach(({ start, name, y }) => {
    const colorGrad = ctx.createLinearGradient(colorBarX, 0, colorBarX + colorBarWidth, 0);
    colorGrad.addColorStop(0, "#000000");
    colorGrad.addColorStop(1, start);
    
    ctx.fillStyle = colorGrad;
    ctx.fillRect(colorBarX, y, colorBarWidth, colorBarHeight - 2);

    // Color name label
    ctx.fillStyle = "rgba(255, 255, 255, 0.5)";
    ctx.font = "bold 8px 'Be Vietnam Pro', system-ui";
    ctx.textAlign = "left";
    ctx.fillText(name, colorBarX + 6, y + colorBarHeight / 2 + 2);
  });
}

// Returns a cancel function to stop the animation
export function renderGhostingTest(canvas: HTMLCanvasElement): () => void {
  const ctx = canvas.getContext("2d")!;
  const w = canvas.width;
  const h = canvas.height;
  const size = Math.min(w, h) * 0.08;
  let x = 0;
  let direction = 1;
  /** Fixed ~480 px/s so ghosting perception is comparable across resolutions */
  const speedPxPerSec = 480;
  let animId: number;
  let lastTs = 0;

  function frame(ts: number) {
    const dt = lastTs ? Math.min((ts - lastTs) / 1000, 0.05) : 0;
    lastTs = ts;

    ctx.fillStyle = "#111";
    ctx.fillRect(0, 0, w, h);

    // Trail hint
    ctx.fillStyle = "rgba(255,255,255,0.05)";
    ctx.fillRect(direction > 0 ? x - size * 2 : x + size, h / 2 - size / 2, size * 2, size);

    // Moving white square
    ctx.fillStyle = "#FFFFFF";
    ctx.fillRect(x, h / 2 - size / 2, size, size);

    if (dt > 0) x += speedPxPerSec * dt * direction;
    if (x + size >= w) {
      x = w - size;
      direction = -1;
    }
    if (x <= 0) {
      x = 0;
      direction = 1;
    }

    animId = requestAnimationFrame(frame);
  }

  animId = requestAnimationFrame(frame);
  return () => cancelAnimationFrame(animId);
}
