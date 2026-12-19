const radians = Math.PI / 180;
const color = rgba => `#${(rgba >>> 0).toString(16).padStart(8, '0')}`;

function surface(width, height) {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  return canvas;
}

// Multiply the sprite or mask once per team color. Animated opacity stays on the draw call.
function tinted(texture, x, y, w, h, rgb) {
  const key = `${x},${y},${w},${h},${rgb}`;
  if (texture.tints.has(key)) return texture.tints.get(key);
  const copy = surface(w, h);
  const ctx = copy.getContext('2d');
  ctx.drawImage(texture.image, x, y, w, h, 0, 0, w, h);
  const pixels = ctx.getImageData(0, 0, w, h);
  const data = pixels.data;
  for (let i = 0; i < data.length; i += 4) {
    data[i] *= (rgb >> 16) / 255;
    data[i + 1] *= ((rgb >> 8) & 255) / 255;
    data[i + 2] *= (rgb & 255) / 255;
  }
  ctx.putImageData(pixels, 0, 0);
  texture.tints.set(key, copy);
  return copy;
}

export function drawing(screen) {
  const textures = new Map();
  let next = 1;
  let ctx = screen.getContext('2d', { alpha: false });
  const main = ctx;

  // Rasterize the built-in system face at one size, then scale it like a sprite.
  const line = surface(1024, 14);
  const type = line.getContext('2d', { willReadFrequently: true });
  type.font = 'bold 12px Verdana, "Liberation Sans", sans-serif';
  type.textBaseline = 'middle';
  function measure(text, size, spacing) {
    const scale = size / line.height;
    type.letterSpacing = `${spacing / scale}px`;
    return type.measureText(text).width * scale;
  }

  return {
    create(width, height, fill) {
      const image = surface(width, height);
      const target = image.getContext('2d');
      if (!target) throw new Error(`Could not allocate ${width} x ${height} game surface.`);
      if (fill) {
        target.fillStyle = color(fill);
        target.fillRect(0, 0, width, height);
      }
      const id = next++;
      textures.set(id, { image, target, smooth: false, tints: new Map() });
      return id;
    },
    remove(id) { textures.delete(id); },
    smooth(id) { textures.get(id).smooth = true; },
    target(id) { ctx = id ? textures.get(id).target : main; },
    pixels(id, bytes) {
      const { image, target, tints } = textures.get(id);
      const pixels = target.createImageData(image.width, image.height);
      bytes.copyTo(new Uint8Array(pixels.data.buffer));
      target.putImageData(pixels, 0, 0);
      tints.clear();
    },
    blit(id, sx, sy, sw, sh, x, y, w, h, ox, oy, angle, tint) {
      const texture = textures.get(id);
      let image = texture.image;
      // The shared atlas addresses render targets from the bottom, Canvas from the top.
      if (sh < 0) {
        sy = image.height - sy + sh;
        sh = -sh;
      }
      const flip = sw < 0;
      sw = Math.abs(sw);
      const rgb = tint >>> 8;
      if (rgb !== 0xffffff) {
        image = tinted(texture, sx, sy, sw, sh, rgb);
        sx = sy = 0;
      }
      ctx.globalAlpha = (tint & 255) / 255;
      ctx.imageSmoothingEnabled = texture.smooth;
      if (angle || flip) {
        ctx.save();
        ctx.translate(x, y);
        ctx.rotate(angle * radians);
        if (flip) ctx.scale(-1, 1);
        ctx.drawImage(image, sx, sy, sw, sh, flip ? ox - w : -ox, -oy, w, h);
        ctx.restore();
      } else {
        ctx.drawImage(image, sx, sy, sw, sh, x - ox, y - oy, w, h);
      }
      ctx.globalAlpha = 1;
    },
    save() { ctx.save(); },
    restore() { ctx.restore(); },
    translate(x, y) { ctx.translate(x, y); },
    scale(x, y) { ctx.scale(x, y); },
    rotate(angle) { ctx.rotate(angle * radians); },
    clip(x, y, w, h) {
      ctx.save();
      ctx.beginPath();
      ctx.rect(x, y, w, h);
      ctx.clip();
    },
    clear(rgba) {
      const { width, height } = ctx.canvas;
      if ((rgba & 255) !== 255) ctx.clearRect(0, 0, width, height);
      ctx.fillStyle = color(rgba);
      ctx.fillRect(0, 0, width, height);
    },
    rectangle(x, y, w, h, rgba, radius) {
      ctx.fillStyle = color(rgba);
      if (!radius) {
        ctx.fillRect(x, y, w, h);
        return;
      }
      ctx.beginPath();
      ctx.roundRect(x, y, w, h, radius);
      ctx.fill();
    },
    gradient(x, y, w, h, start, end) {
      const gradient = ctx.createLinearGradient(x, y, x, y + h);
      gradient.addColorStop(0, color(start));
      gradient.addColorStop(1, color(end));
      ctx.fillStyle = gradient;
      ctx.fillRect(x, y, w, h);
    },
    triangle(ax, ay, bx, by, cx, cy, rgba) {
      ctx.fillStyle = color(rgba);
      ctx.beginPath();
      ctx.moveTo(ax, ay);
      ctx.lineTo(bx, by);
      ctx.lineTo(cx, cy);
      ctx.fill();
    },
    line(x1, y1, x2, y2, width, rgba) {
      ctx.lineWidth = width;
      ctx.strokeStyle = color(rgba);
      ctx.beginPath();
      ctx.moveTo(x1, y1);
      ctx.lineTo(x2, y2);
      ctx.stroke();
    },
    ellipse(x, y, rx, ry, rgba, outline) {
      ctx.beginPath();
      ctx.ellipse(x, y, rx, ry, 0, 0, Math.PI * 2);
      if (outline) {
        ctx.lineWidth = 1;
        ctx.strokeStyle = color(rgba);
        ctx.stroke();
      } else {
        ctx.fillStyle = color(rgba);
        ctx.fill();
      }
    },
    ring(x, y, inner, outer, start, end, rgba) {
      ctx.beginPath();
      ctx.arc(x, y, outer, start * radians, end * radians);
      if (inner > 0) ctx.arc(x, y, inner, end * radians, start * radians, true);
      else ctx.lineTo(x, y);
      ctx.fillStyle = color(rgba);
      ctx.fill();
    },
    measure,
    text(text, x, y, size, spacing, rgba) {
      const scale = size / line.height;
      const width = Math.ceil(measure(text, size, spacing) / scale) + 1;
      type.clearRect(0, 0, width, line.height);
      type.fillStyle = color(rgba | 255);
      type.fillText(text, 0, line.height / 2);
      // Remove antialiasing before enlarging the pixels, not from the game surface.
      const mask = type.getImageData(0, 0, width, line.height);
      for (let i = 3; i < mask.data.length; i += 4) mask.data[i] = mask.data[i] < 112 ? 0 : 255;
      type.putImageData(mask, 0, 0);
      ctx.globalAlpha = (rgba & 255) / 255;
      ctx.imageSmoothingEnabled = false;
      ctx.drawImage(line, 0, 0, width, line.height, x, y, width * scale, size);
      ctx.globalAlpha = 1;
    }
  };
}
