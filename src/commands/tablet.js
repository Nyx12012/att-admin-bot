const { SlashCommandBuilder } = require('discord.js');
const { isSafeName, UserError } = require('../game/text');
const targets = require('../core/targets');

function nameOpt(s, description) {
  return s.addStringOption((o) => o.setName('player').setDescription(description).setRequired(true).setAutocomplete(true).setMaxLength(32));
}

function atLeast(text, major, minor) {
  const m = String(text || '').match(/^BotCore (\d+)\.(\d+)/);
  return Boolean(m) && (Number(m[1]) > major || (Number(m[1]) === major && Number(m[2]) >= minor));
}

async function block(server, name, on) {
  if (!server.botcore) await server.probeBotCore();
  if (!atLeast(server.botcore, 1, 7)) throw new UserError(`Turning the tablet off for one player needs BotCore.Server 1.7 or newer on the game server${server.botcore ? `, this one runs ${server.botcore}` : ''}.`);
  if (!isSafeName(name) || /[,=#!]/.test(name)) throw new UserError('That name cannot be used.');
  const text = String(await server.value(`botcore tablet ${on ? 'block' : 'unblock'} "${name}"`));
  if (/^error/.test(text)) throw new UserError(`BotCore refused: ${text.replace(/^error\s*/, '')}`);
  return text;
}

async function blockedList(server) {
  if (!server.botcore) await server.probeBotCore();
  if (!atLeast(server.botcore, 1, 7)) return null;
  const text = String(await server.value('botcore tablet blocked'));
  const m = text.match(/^blocked (.*)$/);
  if (!m || m[1].trim() === '-') return [];
  return m[1].split(',').map((x) => x.trim()).filter(Boolean);
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('tablet')
    .setDescription('The in-game bot tablet')
    .addSubcommand((s) => nameOpt(s.setName('block').setDescription('Turn the tablet off for one player, online or not'), 'In-game name'))
    .addSubcommand((s) => nameOpt(s.setName('unblock').setDescription('Turn the tablet back on for a player'), 'In-game name'))
    .addSubcommand((s) => s.setName('blocked').setDescription('Who the tablet is off for'))
    .addSubcommand((s) => s.setName('room').setDescription('The staff control room above the map: who is up there, move it, or set its guard')
      .addStringOption((o) => o.setName('spot').setDescription('Move the room: x,y,z, or default').setMaxLength(40))
      .addIntegerOption((o) => o.setName('radius').setDescription('Metres around the room where only the room roles may be (10 to 100, default 30)').setMinValue(10).setMaxValue(100))
      .addBooleanOption((o) => o.setName('guard').setDescription('Move out, then kick, anyone without the room role inside the radius'))),
  access: 'admin',
  block,
  blockedList,

  async autocomplete(ctx, focused) {
    if (!ctx.server) return [];
    if (ctx.sub === 'unblock') {
      const q = String(focused.value).toLowerCase();
      return ((await blockedList(ctx.server).catch(() => null)) || []).filter((n) => n.includes(q)).slice(0, 25);
    }
    return targets.choices(ctx.bot, ctx.server, focused.value);
  },

  async run(ctx) {
    if (ctx.sub === 'room') {
      const server = ctx.needServer();
      const sky = ctx.bot.sky;
      const want = ctx.opt('spot');
      const radius = ctx.opt('radius');
      const guard = ctx.opt('guard');
      const changed = [];
      if (want) {
        if (sky.inside(server).length) throw new UserError('Someone is in the control room. Move it when it is empty.');
        const at = sky.setSpot(server, want);
        ctx.note(`room spot ${at.join(',')}`);
        changed.push('spot');
      }
      if (radius != null) {
        ctx.note(`room radius ${sky.setRadius(server, radius)}`);
        changed.push('radius');
      }
      if (guard != null) {
        ctx.note(`room guard ${sky.setGuard(server, guard) ? 'on' : 'off'}`);
        changed.push('guard');
      }
      let sent = '';
      if (changed.length) {
        const r = await sky.push(server).catch((e) => `not sent: ${e.message}`);
        if (r == null) sent = '\nThe floor and the guard need BotCore.Server 1.8 on the game server; this is saved for when it has it.';
        else if (/^not sent/.test(r)) sent = `\n${r}`;
      }
      const who = sky.inside(server);
      const spot = sky.spot(server).join(', ');
      const list = who.length ? who.map((r) => `- ${r.key}, seat ${r.k + 1}`).join('\n') : 'Nobody is up there.';
      const shown = await sky.show(server).catch(() => null);
      const guardText = `Guard: ${sky.guard(server) ? 'on' : 'off'}, radius ${sky.radius(server)} m`;
      const serverText = shown ? `\nOn the server:\n\`\`\`\n${shown.slice(0, 1500)}\n\`\`\`` : '';
      return ctx.info('Control room', `Spot: ${spot}\n${guardText}${changed.length ? ` (saved: ${changed.join(', ')})` : ''}${sent}\n${list}${serverText}`);
    }
    const s = ctx.needOnline();
    if (ctx.sub === 'blocked') {
      const list = await blockedList(s);
      if (list == null) throw new UserError(`This needs BotCore.Server 1.7 or newer on the game server${s.botcore ? `, this one runs ${s.botcore}` : ''}.`);
      return ctx.info('Tablet off for', list.length ? list.map((n) => `- ${n}`).join('\n') : 'Nobody. Everyone gets the pages `tablet.txt` gives their roles.');
    }
    const name = ctx.name();
    const on = ctx.sub === 'block';
    const text = await block(s, name, on);
    ctx.note(`${on ? 'block' : 'unblock'} ${name}: ${text}`);
    if (/^already/.test(text)) return ctx.info('Already off', `The tablet was already off for **${name}**.`);
    if (/^not blocked/.test(text)) return ctx.info('Not blocked', `The tablet was not off for **${name}**.`);
    return ctx.ok(on ? 'Tablet off' : 'Tablet back on', on ? `**${name}** loses the bot bubble within a few seconds and every tablet request from them is refused.` : `**${name}** gets the bot bubble back within a few seconds.`);
  },
};
