package andrey.status.mixin;
import net.minecraft.server.MinecraftServer;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.gen.Accessor;
@Mixin(value=MinecraftServer.class,remap=false)
public interface StatusAccessor {
    @Accessor("cachedServerStatus") String andrey$originalStatus();
}
