const { SlashCommandBuilder } = require('discord.js');
const { addBool } = require('../core/opts');

function ago(at) {
  return `<t:${Math.floor(at / 1000)}:R>`;
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('crashwatch')
    .setDescription('The bot watches the game server, logs crashes and starts it again')
    .addSubcommand((s) => s.setName('status').setDescription('What the bot sees and the last crashes'))
    .addSubcommand((s) => addBool(s.setName('autorestart').setDescription('Start the server again after a crash'), 'on', 'On or off')),
  access: 'admin',

  async run(ctx) {
    const s = ctx.needServer();
    const p = ctx.bot.power;
    if (ctx.sub === 'autorestart') {
      const on = ctx.opt('on') === true;
      p.setAutoRestart(s, on);
      ctx.note(on ? 'on' : 'off');
      return ctx.ok('Auto restart', on ? 'On. After a crash the bot starts the server again in 10 seconds, and stops trying after 3 crashes in 10 minutes.' : 'Off. Crashes are still logged; start the server with /boot.');
    }
    const w = p.state(s);
    const lines = [];
    if (!p.exeOf(s)) {
      lines.push('Not watching: the server has not been started with BotCore on this PC yet, so the bot does not know which program it is.');
    } else {
      await p.tick(s).catch(() => {});
      lines.push(w.pid ? `Watching process ${w.pid}${w.since ? `, up since ${ago(w.since)}` : ''}.` : 'The game server is not running.');
      if (w.copies > 1) lines.push(`${w.copies} copies are running. Close the newer one by hand.`);
    }
    lines.push(`Auto restart: ${p.autoRestart(s) ? 'on' : 'off'}${p.canBoot(s) ? '' : ' (the bot cannot start this server yet)'}.`);
    const list = p.crashes(s).slice(-5).reverse();
    lines.push(list.length ? `Last crashes:\n${list.map((c) => `${ago(c.at)}: process ${c.pid}${c.up == null ? '' : `, up ${Math.round(c.up / 60)} min`}`).join('\n')}` : 'No crashes logged.');
    return ctx.ok('Crash watch', lines.join('\n'));
  },
};
