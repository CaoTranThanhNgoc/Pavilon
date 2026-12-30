using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    public enum ItemState { Pending, Cooking, Ready, Carried, Served, Canceled }

    public class OrderItem
    {
        public DishDef dish;
        public Customer owner;
        public ItemState state;
        public bool claimed;      // đã có bồi bàn nhận bưng
        public Vector2 pickupPos;
        public float readyTime;
        public float orderTime;   // lúc khách gọi món: món của ai gọi trước được bưng trước
        public DeliveryTicket ticket; // khác null: đơn online, bồi bàn mang ra quầy giao hàng

        public bool Delivery => ticket != null;
        public bool OwnerWaiting => Delivery ? ticket.Waiting : owner != null && owner.State == CState.WaitingFood;
    }

    /// Sổ đơn chung: nối sảnh → bếp/dây chuyền → bồi bàn.
    public class OrderSystem : MonoBehaviour
    {
        public static OrderSystem I { get; private set; }
        public readonly List<OrderItem> Items = new List<OrderItem>();

        void Awake() => I = this;

        void LateUpdate() =>
            Items.RemoveAll(i => i.state == ItemState.Served || i.state == ItemState.Canceled);

        public void Add(OrderItem item)
        {
            item.orderTime = Time.time;
            Items.Add(item);
        }

        public OrderItem FirstPending(DishDef d)
        {
            foreach (var i in Items) if (i.dish == d && i.state == ItemState.Pending) return i;
            return null;
        }

        public int CountPending(DishDef d)
        {
            int n = 0;
            foreach (var i in Items) if (i.dish == d && i.state == ItemState.Pending) n++;
            return n;
        }

        public int CountPending()
        {
            int n = 0;
            foreach (var i in Items) if (i.state == ItemState.Pending) n++;
            return n;
        }

        public int CountCooking()
        {
            int n = 0;
            foreach (var i in Items) if (i.state == ItemState.Cooking) n++;
            return n;
        }

        public int CountReadyUnclaimed()
        {
            int n = 0;
            foreach (var i in Items) if (i.state == ItemState.Ready && !i.claimed) n++;
            return n;
        }

        public void MarkReady(OrderItem item, Vector2 pickup)
        {
            item.state = ItemState.Ready;
            item.pickupPos = pickup;
            item.readyTime = Time.time;
        }

    }
}
