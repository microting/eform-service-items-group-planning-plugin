// Copyright (c) 2007 - 2019 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace ServiceItemsGroupPlanningPlugin.Scheduler.Jobs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Infrastructure.Helpers;
    using Messages;
    using Microsoft.EntityFrameworkCore;
    using Microting.eForm.Infrastructure.Constants;
    using Microting.ItemsGroupPlanningBase.Infrastructure.Data;
    using Microting.ItemsGroupPlanningBase.Infrastructure.Data.Entities;
    using Microting.ItemsGroupPlanningBase.Infrastructure.Enums;
    using Rebus.Bus;

    public class SearchListJob : IJob
    {
        private readonly ItemsGroupPlanningPnDbContext _dbContext;
        private readonly IBus _bus;

        public SearchListJob(DbContextHelper dbContextHelper, IBus bus)
        {
            _dbContext = dbContextHelper.GetDbContext();
            _bus = bus;
        }

        public async Task Execute()
        {
            Console.WriteLine("SearchListJob.Execute got called");
            var now = DateTime.UtcNow;
            var lastDayOfMonth = new DateTime(now.Year, now.Month, 1).AddMonths(1).AddDays(-1).Day;


            var baseQuery = _dbContext.ItemLists.Where(x =>
                (x.RepeatUntil == null || DateTime.UtcNow <= x.RepeatUntil) &&
                x.WorkflowState != Constants.WorkflowStates.Removed);

            var dailyListsQuery = baseQuery
                .Where(x => x.RepeatType == RepeatType.Day 
                            && (x.LastExecutedTime == null || 
                                now.AddDays(-x.RepeatEvery) >= x.LastExecutedTime));

            var weeklyListsQuery = baseQuery
                .Where(x => x.RepeatType == RepeatType.Week 
                            && (x.LastExecutedTime == null || 
                                (now.AddDays(-x.RepeatEvery * 7) >= x.LastExecutedTime && x.DayOfWeek == now.DayOfWeek)));

            var monthlyListsQuery = baseQuery
                .Where(x => x.RepeatType == RepeatType.Month 
                            && (x.LastExecutedTime == null || 
                                ((x.DayOfMonth <= now.Day || now.Day == lastDayOfMonth) &&
                                 ((now.Month - x.LastExecutedTime.Value.Month) + 12 * (now.Year - x.LastExecutedTime.Value.Year) >= x.RepeatEvery))));
            
//            Console.WriteLine($"Daily lists query: {dailyListsQuery.ToSql()}");
//            Console.WriteLine($"Weekly lists query: {weeklyListsQuery.ToSql()}");
//            Console.WriteLine($"Monthly lists query: {monthlyListsQuery.ToSql()}");

            var dailyLists = await dailyListsQuery.ToListAsync();
            var weeklyLists = await weeklyListsQuery.ToListAsync();
            var monthlyLists = await monthlyListsQuery.ToListAsync();

            Console.WriteLine($"Found {dailyLists.Count} daily lists");
            Console.WriteLine($"Found {weeklyLists.Count} weekly lists");
            Console.WriteLine($"Found {monthlyLists.Count} monthly lists");

            var scheduledItemLists = new List<ItemList>();
            scheduledItemLists.AddRange(dailyLists);
            scheduledItemLists.AddRange(weeklyLists);
            scheduledItemLists.AddRange(monthlyLists);

            foreach (var list in scheduledItemLists)
            {
                list.LastExecutedTime = now;
                await list.Update(_dbContext);

                await _bus.SendLocal(new ScheduledItemExecuted(list.Id));

                Console.WriteLine($"List {list.Name} executed");
            }
        }
    }
}