// Copyright (c) 2007 - 2019 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Microting.eForm.Infrastructure.Data.Entities;

namespace ServiceItemsGroupPlanningPlugin.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Infrastructure.Helpers;
    using Messages;
    using Microsoft.EntityFrameworkCore;
    using Microting.eForm.Dto;
    using Microting.ItemsGroupPlanningBase.Infrastructure.Data;
    using OpenStack.NetCoreSwiftClient.Extensions;
    using Rebus.Bus;
    using Rebus.Handlers;

    public class ScheduledItemExecutedHandler : IHandleMessages<ScheduledItemExecuted>
    {
        private readonly ItemsGroupPlanningPnDbContext _dbContext;
        private readonly eFormCore.Core _sdkCore;
        private readonly IBus _bus;

        public ScheduledItemExecutedHandler(eFormCore.Core sdkCore, DbContextHelper dbContextHelper, IBus bus)
        {
            _sdkCore = sdkCore;
            _dbContext = dbContextHelper.GetDbContext();
            _bus = bus;
        }

        #pragma warning disable 1998
        public async Task Handle(ScheduledItemExecuted message)
        {
            var siteIds = _dbContext.PluginConfigurationValues.FirstOrDefault(x => x.Name == "ItemsPlanningBaseSettings:SiteIds");
            var list = await _dbContext.ItemLists.SingleOrDefaultAsync(x => x.Id == message.itemListId);

            Language language = await _sdkCore.DbContextHelper.GetDbContext().Languages
                .SingleAsync(x => x.LanguageCode == "da");
            var mainElement = _sdkCore.ReadeForm(list.RelatedEFormId, language);
            string folderId = getFolderId(list.Name).ToString();

            if (siteIds == null || siteIds.Value.IsNullOrEmpty())
            {
                Console.WriteLine("SiteIds not set");
                return;
            }

            Console.WriteLine($"SiteIds {siteIds}");

            foreach (var item in list.Items)
            {
                await _bus.SendLocal(new ItemCaseCreate(list.Id, item.Id, list.RelatedEFormId, list.Name));
            }
        }

        private int getFolderId(string name)
        {
            List<FolderDto> folderDtos = _sdkCore.FolderGetAll(true).Result;

            bool folderAlreadyExist = false;
            int microtingUId = 0;
            foreach (FolderDto folderDto in folderDtos)
            {
                if (folderDto.Name == name)
                {
                    folderAlreadyExist = true;
                    microtingUId = (int)folderDto.MicrotingUId;
                }
            }

            if (!folderAlreadyExist)
            {
                List<KeyValuePair<string, string>> names =
                    new List<KeyValuePair<string, string>>
                    {
                        new("da", name)
                    };

                List<KeyValuePair<string, string>> descriptions =
                    new List<KeyValuePair<string, string>>
                    {
                        new("da", "")
                    };
                _sdkCore.FolderCreate(names, descriptions, null);
                folderDtos = _sdkCore.FolderGetAll(true).Result;

                foreach (FolderDto folderDto in folderDtos)
                {
                    if (folderDto.Name == name)
                    {
                        microtingUId = (int)folderDto.MicrotingUId;
                    }
                }
            }

            return microtingUId;
        }
    }
}
