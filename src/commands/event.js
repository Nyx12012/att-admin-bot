const { SlashCommandBuilder } = require('discord.js');
const { addPlayer, addInt } = require('../core/opts');
const { UserError, quoteName } = require('../game/text');

async function fireworks(server, { player = null, seconds = 30 } = {}) {
  if (!server.canShow()) throw new UserError('Fireworks need BotCore 1.11 on the server, and players see them with BotCore.Client 1.13.');
  const where = player ? `"player:${quoteName(player).slice(1, -1)}"` : 'hall';
  const s = Math.max(5, Math.min(120, Math.round(seconds || 30)));
  const text = await server.show(`fireworks ${where} ${s} 0`);
  const n = Number((text.match(/shown to (\d+)/) || [])[1] || 0);
  return { seconds: s, shown: n, where: player || 'the Town Hall' };
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('event')
    .setDescription('Moments for everyone in game')
    .addSubcommand((s) => addInt(addPlayer(s.setName('fireworks').setDescription('Fireworks over the Town Hall or over a player'), { required: false, description: 'Over this player instead of the Town Hall' }), 'seconds', 'How long (default 30)', { required: false, min: 5, max: 120 })),
  access: 'admin',
  fireworks,

  async run(ctx) {
    const s = ctx.needOnline();
    const p = ctx.player('player', { required: false });
    const r = await fireworks(s, { player: p, seconds: ctx.opt('seconds') || 30 });
    ctx.note(`fireworks over ${r.where} for ${r.seconds} s`);
    return ctx.ok('Fireworks', `Over ${r.where} for ${r.seconds} seconds. ${r.shown} player${r.shown === 1 ? '' : 's'} with BotCore.Client 1.13 see${r.shown === 1 ? 's' : ''} them.`);
  },
};
