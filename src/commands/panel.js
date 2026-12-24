const { SlashCommandBuilder } = require('discord.js');
const { quoteName, isSafeName } = require('../game/text');

async function fromMod(ctx, s, wins) {
  const link = ctx.bot.links.of(s, ctx.user.id);
  const head = `${s.name} runs ${wins.split(' ').slice(0, 2).join(' ')}, and that serves the panel for it.`;
  if (!link || !isSafeName(link.username)) return ctx.info('Panel', `${head}\nLink your game account with /link so the bot can ask TavernPanel for your sign-in link, or ask the server owner for one.`);
  const r = await s.run(`tavernpanel link ${quoteName(link.username)}`, { allowError: true }).catch((e) => ({ error: e.message }));
  const text = String((r && (r.error || (typeof r.result === 'string' && r.result) || r.resultString)) || '').trim();
  const url = !r.error && text.match(/^(https?:\/\/\S+)\s*(.*)$/);
  if (!url) return ctx.warn('Panel', `${head}\nTavernPanel gave no link: ${text.replace(/^Refused:\s*/, '') || 'no answer'}.`);
  ctx.bot.panel.record(s, ctx.user.tag, 'link', link.username, '', true, 'from TavernPanel');
  return ctx.ok('Panel link', `${url[1]}\n${url[2] ? `${url[2].replace(/^\(|\)$/g, '')}. ` : ''}From the TavernPanel on ${s.name}. Do not share it.`);
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('panel')
    .setDescription('A one-time sign-in link to the web admin panel'),
  access: 'everyone',

  async run(ctx) {
    const s = ctx.needServer();
    const p = ctx.bot.panel;
    const roles = await p.rolesFor(ctx.i);
    if (!roles[s.id]) return ctx.warn('No panel role', 'The panel is for the owner, admins (Administrator, or panel.admin granted with /permissions) and moderators (panel granted with /permissions).');
    const wins = await p.modOf(s);
    if (wins) return fromMod(ctx, s, wins);
    if (!p.settings().on) return ctx.warn('Panel off', 'The web panel is off in the bot settings. Set PANEL=on in .env and start the bot again.');
    if (!p.base()) return ctx.warn('Panel not running', `The web panel could not start${p.error ? `: ${p.error}` : ''}. See the bot window.`);
    const url = p.makeLink(ctx.user, roles, s.id);
    p.record(s, ctx.user.tag, 'link', '', '', true, `${roles[s.id]} on ${Object.keys(roles).join(', ')}`);
    const here = p.host === '127.0.0.1' || p.host === '::1' ? '\nThe panel listens on this PC only (PANEL_HOST), so open the link on the bot PC.' : '';
    return ctx.ok('Panel link', `${url}\nOne use, within 10 minutes. You stay signed in for 12 hours as ${roles[s.id]}. Do not share it.${here}`);
  },
};
