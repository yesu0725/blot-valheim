using System;
using System.Collections.Generic;
using Splatform;
using UnityEngine;

namespace Blot
{
    // Someone the server is dealing with: a remote peer, or the host's own player on a
    // local world (who has no ZNetPeer).
    public class Who
    {
        public string Account = "";     // Steam: the SteamID64; other platforms: "Xbox_..." etc.
        public string Name = "";
        public long Uid;                // routed-RPC id (peer uid, or our own id for the host)
        public bool IsHost;
        public ZNetPeer Peer;

        // The character's player id (what Piece.m_creator holds). Read from the character's
        // ZDO ("playerID"): ZNetPeer.m_playerID is never filled in this game build - no client
        // sends the "PlayerID" RPC - so it is always 0 on a dedicated server.
        public long PlayerId
        {
            get
            {
                if (IsHost) return Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;
                if (Peer == null) return 0L;
                try
                {
                    if (!Peer.m_characterID.IsNone())
                    {
                        var zdo = ZDOMan.instance.GetZDO(Peer.m_characterID);
                        if (zdo != null)
                        {
                            long id = zdo.GetLong(ZDOVars.s_playerID, 0L);
                            if (id != 0L) return id;
                        }
                    }
                }
                catch { }
                return Peer.m_playerID;
            }
        }

        public Vector3 Position
        {
            get
            {
                if (IsHost) return Player.m_localPlayer != null ? Player.m_localPlayer.transform.position : Vector3.zero;
                if (Peer == null) return Vector3.zero;
                try
                {
                    if (!Peer.m_characterID.IsNone())
                    {
                        var zdo = ZDOMan.instance.GetZDO(Peer.m_characterID);
                        if (zdo != null) return zdo.GetPosition();
                    }
                }
                catch { }
                return Peer.GetRefPos();
            }
        }
    }

    internal static class Accounts
    {
        // "Steam_7656..." -> "7656..." (the form ServerGuard and adminlist.txt use).
        public static string Normalize(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            id = id.Trim();
            return id.StartsWith("Steam_", StringComparison.OrdinalIgnoreCase) ? id.Substring(6) : id;
        }

        public static string OfPeer(ZNetPeer peer)
        {
            try { return peer?.m_socket != null ? Normalize(peer.m_socket.GetHostName()) : ""; }
            catch { return ""; }
        }

        public static string Local()
        {
            try { return Normalize(PlatformManager.DistributionPlatform.LocalUser.PlatformUserID.ToString()); }
            catch { return ""; }
        }

        public static bool IsLocalHost =>
            ZNet.instance != null && ZNet.instance.IsServer() && !BlotPlugin.IsHeadless;

        // The routed-RPC sender: a peer, or (local world) ourselves.
        public static Who FromSender(long sender)
        {
            if (ZNet.instance == null) return null;
            if (ZRoutedRpc.instance != null && sender == ZRoutedRpc.instance.m_id)
            {
                if (!IsLocalHost) return null;
                return new Who
                {
                    Account = Local(),
                    Name = Game.instance != null ? Game.instance.GetPlayerProfile().GetName() : "Host",
                    Uid = sender,
                    IsHost = true,
                };
            }
            var peer = ZNet.instance.GetPeer(sender);
            return peer == null ? null : FromPeer(peer);
        }

        public static Who FromPeer(ZNetPeer peer) => new Who
        {
            Account = OfPeer(peer),
            Name = peer.m_playerName ?? "",
            Uid = peer.m_uid,
            Peer = peer,
        };

        // Everyone in the world right now with a spawned character.
        public static List<Who> Online()
        {
            var list = new List<Who>();
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return list;
            foreach (var p in ZNet.instance.GetPeers())
            {
                if (p == null || !p.IsReady() || p.m_characterID.IsNone()) continue;
                list.Add(FromPeer(p));
            }
            if (IsLocalHost && Player.m_localPlayer != null && ZRoutedRpc.instance != null)
                list.Add(FromSender(ZRoutedRpc.instance.m_id));
            return list;
        }

        public static Who FindOnline(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;
            query = query.Trim();
            foreach (var w in Online())
                if (w.Account == Normalize(query) || string.Equals(w.Name, query, StringComparison.OrdinalIgnoreCase))
                    return w;
            return null;
        }

        // Client side: the account of a visible player, from the server's player list.
        public static string OfPlayer(Player player)
        {
            if (player == null || ZNet.instance == null) return "";
            if (player == Player.m_localPlayer) return Local();
            try
            {
                var id = player.GetZDOID();
                foreach (var info in ZNet.instance.GetPlayerList())
                    if (info.m_characterID == id) return Normalize(info.m_userInfo.m_id.ToString());
            }
            catch { }
            return "";
        }
    }
}
