        // Shared Rust hooks: one handler per hook, calling each module in order (a module that blocks ends the chain).
        object OnEntityTakeDamage(BaseCombatEntity ent, HitInfo info)
        {
            if (ent == null || info == null) return null;
            var r = PianoDamage(ent) ?? ApsDamage(ent, info) ?? NpcDamage(ent, info) ?? ZoneDamage(ent, info);
            if (r != null) return r;
            LawDamage(ent, info); ProfDamage(ent, info);
            return null;
        }
        void OnEntityKill(BaseNetworkable ent) { if (ent != null) LimitsKill(ent); }
        void OnEntityDeath(BaseCombatEntity ent, HitInfo info) { if (ent == null) return; LawEntityDeath(ent, info); NpcDeath(ent); }
        object OnPlayerDeath(BasePlayer p, HitInfo info) { if (p != null) { PianoDeath(p); LawPlayerDeath(p, info); } return null; }
        void OnActiveItemChanged(BasePlayer p, Item oldItem, Item newItem)
        {
            if (!Real(p) || newItem == null) return;
            if (ZoneHeldBlocked(p, newItem)) return;
            LawActiveItem(p, newItem);
        }
        object CanLootEntity(BasePlayer p, StorageContainer c) { return pmDress.Values.Any(d => d.Box == c) ? null : LawLoot(p, c); }
        object CanLootEntity(BasePlayer p, LootableCorpse c) { return LawLoot(p, c); }
        object CanLootEntity(BasePlayer p, DroppedItemContainer c) { return LawLoot(p, c); }
        object CanMountEntity(BasePlayer p, BaseMountable m)
        {
            if (!Real(p) || IsAdmin(p) || !(m?.VehicleParent() != null || m is BaseVehicle)) return null;
            if (RuleOf(p, "mount.vehicles") == "false") { Msg(p, "No vehicles here."); return false; }
            return null;
        }
        object CanCraft(ItemCrafter crafter, ItemBlueprint bp, int amount, bool free)
        {
            var p = crafter?.owner; if (!Real(p) || IsAdmin(p)) return null;
            if (RuleOf(p, "crafting") == "false") { Msg(p, "No crafting here."); return false; }
            return null;
        }
