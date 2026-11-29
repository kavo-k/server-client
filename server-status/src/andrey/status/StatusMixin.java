package andrey.status.mixin;
import andrey.status.AndreyStatus;
import net.minecraft.network.FriendlyByteBuf;
import net.minecraft.network.protocol.status.ClientboundStatusResponsePacket;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;
@Mixin(value=ClientboundStatusResponsePacket.class,remap=false)
public abstract class StatusMixin {
    @Inject(method="write",at=@At("HEAD"),cancellable=true,remap=false)
    private void andrey$status(FriendlyByteBuf buffer,CallbackInfo result) {
        String status=AndreyStatus.response(null);
        if(status!=null) {buffer.writeUtf(status);result.cancel();}
    }
}
