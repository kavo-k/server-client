package andrey.status;

import andrey.status.mixin.StatusAccessor;
import com.google.gson.JsonArray;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;
import net.minecraft.server.MinecraftServer;
import net.neoforged.api.distmarker.Dist;
import net.neoforged.fml.common.Mod;
import net.neoforged.neoforge.common.NeoForge;
import net.neoforged.neoforge.event.tick.ServerTickEvent;
import net.neoforged.neoforge.event.server.ServerStoppedEvent;

@Mod(value="andrey_status",dist=Dist.DEDICATED_SERVER)
public final class AndreyStatus {
    private static volatile String status;
    private int ticks;
    public AndreyStatus() {
        NeoForge.EVENT_BUS.addListener(this::tick);
        NeoForge.EVENT_BUS.addListener(this::stop);
    }
    private void stop(ServerStoppedEvent event) {status=null;}
    private void tick(ServerTickEvent.Post event) {
        if(++ticks%20!=0)return;
        MinecraftServer server=event.getServer();
        // The original cached response is read through the accessor, not the injected method.
        String original=((StatusAccessor)server).andrey$originalStatus();
        if(original==null || server.overworld()==null)return;
        try {
            JsonObject root=JsonParser.parseString(original).getAsJsonObject();
            JsonObject extra=new JsonObject();extra.addProperty("version",1);
            extra.addProperty("border",server.overworld().getWorldBorder().getSize());
            if(!server.hidesOnlinePlayers()) {
                JsonArray names=new JsonArray();
                server.getPlayerList().getPlayers().forEach(p->names.add(p.getGameProfile().getName()));
                extra.add("players",names);
            }
            root.add("andrey",extra);
            if(root.has("players")) {
                root.getAsJsonObject("players").addProperty("online",server.getPlayerList().getPlayerCount());
                root.getAsJsonObject("players").addProperty("max",server.getPlayerList().getMaxPlayers());
            }
            status=root.toString();
        } catch(RuntimeException ex) {
            status=null;
            if(ticks%1200==0)System.err.println("[AndreyStatus] Could not refresh status: "+ex.getClass().getSimpleName());
        }
    }
    public static String response(String original) {String cached=status;return cached==null?original:cached;}
}
