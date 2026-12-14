using Kitchen;
using KitchenData;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace PracticeSkipCourse
{
    /// <summary>
    /// In practice mode, a tap of L3 or period moves every seated customer group on to its next
    /// meal. That is usually the next course, but it is the next dish of the same course where
    /// guests order every dish (Upton Abbey), and it can be a repeat of the course if the game
    /// rolls one. Holding the button moves them past the whole course, to the next one on the
    /// menu, as soon as the hold time is up. A group with nothing left leaves.
    ///
    /// The game finds this class through IModSystem and adds it to the simulation, which only
    /// runs on the host.
    /// </summary>
    [UpdateInGroup(typeof(UpdateCustomerStatesGroup), OrderFirst = true)]
    public class SkipCourseSystem : GameSystemBase, IModSystem
    {
        // Holding this long skips the course; letting go sooner skips one meal.
        private const float MaxTapSeconds = 0.4f;

        private EntityQuery _groups;
        private EntityQuery _starters;
        private EntityQuery _mains;
        private EntityQuery _desserts;
        private EntityQuery _menu;
        private bool _wasHeld;
        private float _pressedAt;
        private bool _courseSkipped;

        protected override void Initialise()
        {
            base.Initialise();

            // Only groups that are part-way through a meal. Groups still queueing,
            // walking to a table or leaving are left alone.
            _groups = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<CCustomerGroup>(),
                    ComponentType.ReadOnly<CGroupMealPhase>()
                },
                Any = new[]
                {
                    ComponentType.ReadOnly<CGroupChoosingOrder>(),
                    ComponentType.ReadOnly<CGroupReadyToOrder>(),
                    ComponentType.ReadOnly<CGroupAwaitingOrder>(),
                    ComponentType.ReadOnly<CGroupEating>(),
                    ComponentType.ReadOnly<CGroupAwaitingExtra>()
                }
            });

            _starters = GetEntityQuery(typeof(CMenuItem), typeof(CMenuItemStarter));
            _mains = GetEntityQuery(typeof(CMenuItem), typeof(CMenuItemMain));
            _desserts = GetEntityQuery(typeof(CMenuItem), typeof(CMenuItemDessert));

            // The same query the game picks dishes from, so the dishes come in the same order.
            _menu = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<CMenuItem>() },
                None = new[] { ComponentType.ReadOnly<CDisabledMenuItem>() }
            });

            Debug.Log("[PracticeSkipCourse] Loaded. In practice mode, tap L3 or period to skip a meal, hold to skip a course.");
        }

        protected override void OnUpdate()
        {
            // A hold acts once, as soon as the time is up. A tap acts on release, because only
            // then is it known not to be a hold. Real time is used so that the game's speed doesn't change the limit.
            bool held = IsSkipHeld();
            float now = UnityEngine.Time.unscaledTime;
            if (held && !_wasHeld)
            {
                _pressedAt = now;
                _courseSkipped = false;
            }

            bool longEnough = now - _pressedAt > MaxTapSeconds;
            bool wholeCourse = held && longEnough && !_courseSkipped;
            bool oneMeal = !held && _wasHeld && !longEnough && !_courseSkipped;
            _wasHeld = held;

            // Used up even if nothing can be skipped right now, so that a button still held
            // when the game is unpaused does nothing.
            _courseSkipped |= wholeCourse;

            if (!(wholeCourse || oneMeal) || !Has<SPracticeMode>() || Time.IsPaused)
            {
                return;
            }

            using (NativeArray<Entity> groups = _groups.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity group in groups)
                {
                    Skip(group, wholeCourse);
                }

                Debug.Log($"[PracticeSkipCourse] Skipped a {(wholeCourse ? "course" : "meal")} for {groups.Length} group(s).");
            }
        }

        private static bool IsSkipHeld()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.periodKey.isPressed)
            {
                return true;
            }

            foreach (Gamepad gamepad in Gamepad.all)
            {
                if (gamepad.leftStickButton.isPressed)
                {
                    return true;
                }
            }

            return false;
        }

        private void Skip(Entity group, bool wholeCourse)
        {
            MenuPhase current = EntityManager.GetComponentData<CGroupMealPhase>(group).Phase;

            // True once the group has ordered the meal it is on.
            bool hasOrdered = Has<CGroupAwaitingOrder>(group)
                || Has<CGroupEating>(group)
                || Has<CGroupAwaitingExtra>(group);

            using NativeArray<CGroupMember> members =
                EntityManager.GetBuffer<CGroupMember>(group).ToNativeArray(Allocator.Temp);

            // Guests who haven't ordered yet are skipping the dish they were about to ask for.
            if (!wholeCourse && !hasOrdered && HasStatus(RestaurantStatus.CustomersOrderEveryDish))
            {
                MarkNextDishOrdered(members, current);
            }

            // For a single meal, decide as the game does when one has been eaten: stay on this
            // course if someone has dishes left, or if the group rolls a repeat (only once).
            bool stay = !wholeCourse && HasDishesLeft(members);
            if (!wholeCourse
                && hasOrdered
                && !Has<CGroupHasRepeatedOrder>(group)
                && Random.value < EntityManager.GetComponentData<CCustomerSettings>(group).Ordering.RepeatCourseModifier)
            {
                Set<CGroupHasRepeatedOrder>(group);
                stay = true;
            }

            MenuPhase next = current;
            if (!stay)
            {
                next = current.Next();
                while (next != MenuPhase.Complete && !IsOnMenu(next))
                {
                    next = next.Next();
                }

                ForgetOrderedDishes(members);
            }

            ClearCurrentCourse(group);
            Set(group, new CGroupMealPhase { Phase = next });
            Set<CGroupStateChanged>(group);

            if (next == MenuPhase.Complete)
            {
                // The game's own leaving logic frees the table and leaves the dirty plates.
                Set<CGroupStartLeaving>(group);
                return;
            }

            // Turn food that was already served into dirty plates, as when a meal is eaten.
            if (hasOrdered
                && Require(group, out CAssignedTable assigned)
                && assigned.Table != Entity.Null
                && !Has<CTableSpawnDirt>(assigned.Table))
            {
                Set(assigned.Table, new CTableSpawnDirt { ReuseConsumables = true });
            }

            // "Already picked a course, no thinking time left": the group is ready to order
            // at once. This also avoids the game's random chance of declining dessert.
            Set(group, new CGroupChoosingOrder { HasSelectedCourse = true, RemainingTime = 0f });
        }

        /// <summary>
        /// Where guests order every dish, records each guest's next dish as ordered. Follows the
        /// game's choice: the first dish of this course on the menu that the guest hasn't had.
        /// </summary>
        private void MarkNextDishOrdered(NativeArray<CGroupMember> members, MenuPhase phase)
        {
            using NativeArray<CMenuItem> menu = _menu.ToComponentDataArray<CMenuItem>(Allocator.Temp);
            foreach (CGroupMember member in members)
            {
                Entity guest = member;
                Require(guest, out CGroupOrderEverything history);

                bool marked = false;
                bool more = false;
                foreach (CMenuItem item in menu)
                {
                    if (item.Phase != phase || history.AlreadyOrdered.Contains(item.SourceDish))
                    {
                        continue;
                    }

                    if (marked)
                    {
                        more = true;
                        break;
                    }

                    history.AlreadyOrdered.Add(item.SourceDish);
                    marked = true;
                }

                history.HasOrderedEverything = !more;
                Set(guest, history);
            }
        }

        private bool HasDishesLeft(NativeArray<CGroupMember> members)
        {
            foreach (CGroupMember member in members)
            {
                if (Require((Entity)member, out CGroupOrderEverything history) && !history.HasOrderedEverything)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Starts each guest's list of dishes afresh for a new course.</summary>
        private void ForgetOrderedDishes(NativeArray<CGroupMember> members)
        {
            foreach (CGroupMember member in members)
            {
                Entity guest = member;
                if (Has<CGroupOrderEverything>(guest))
                {
                    Set(guest, default(CGroupOrderEverything));
                }
            }
        }

        private bool IsOnMenu(MenuPhase phase)
        {
            switch (phase)
            {
                case MenuPhase.Starter:
                    return !_starters.IsEmpty;
                case MenuPhase.Main:
                    return !_mains.IsEmpty;
                case MenuPhase.Dessert:
                    return !_desserts.IsEmpty;
                default:
                    return false;
            }
        }

        /// <summary>Removes the group's meal state and any order it has outstanding.</summary>
        private void ClearCurrentCourse(Entity group)
        {
            EntityManager.RemoveComponent<CGroupChoosingOrder>(group);
            EntityManager.RemoveComponent<CGroupReadyToOrder>(group);
            EntityManager.RemoveComponent<CGroupAwaitingOrder>(group);
            EntityManager.RemoveComponent<CGroupEating>(group);
            EntityManager.RemoveComponent<CGroupAwaitingExtra>(group);

            // Removing the marker makes the game delete the order's item entities.
            EntityManager.RemoveComponent<CWaitingForItem>(group);
            EntityManager.RemoveComponent<CWaitingForItem.Marker>(group);
            EntityManager.RemoveComponent<CRequestWaitingForItem>(group);

            EntityManager.RemoveComponent<CGroupPromptedForOrder>(group);
            EntityManager.RemoveComponent<CGroupForceChangedMind>(group);
            EntityManager.RemoveComponent<CGroupTriggerChangedMind>(group);
            EntityManager.RemoveComponent<CGroupSuspendedEatingTime>(group);
            EntityManager.RemoveComponent<CEatingTimeFactor>(group);
        }
    }
}
