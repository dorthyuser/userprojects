<?xml version="1.0" encoding="UTF-8"?>
<!-- Web shop order to the entity A_SalesOrder of SAP S/4HANA's API_SALES_ORDER_SRV -->
<xsl:stylesheet version="2.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="xml" encoding="UTF-8" omit-xml-declaration="yes" indent="no"/>

  <!-- The sales area: properties of the integration flow -->
  <xsl:param name="salesOrganization"/>
  <xsl:param name="distributionChannel"/>
  <xsl:param name="division"/>

  <xsl:template match="/request">
    <A_SalesOrder>
      <A_SalesOrderType>
        <SalesOrderType>OR</SalesOrderType>
        <SalesOrganization><xsl:value-of select="$salesOrganization"/></SalesOrganization>
        <DistributionChannel><xsl:value-of select="$distributionChannel"/></DistributionChannel>
        <OrganizationDivision><xsl:value-of select="$division"/></OrganizationDivision>
        <SoldToParty><xsl:value-of select="customerNumber"/></SoldToParty>
        <PurchaseOrderByCustomer><xsl:value-of select="orderNumber"/></PurchaseOrderByCustomer>
        <to_Item>
          <!-- The same article can be in the basket twice: one order item per article, its quantities added up -->
          <xsl:for-each-group select="items" group-by="normalize-space(sku)">
            <A_SalesOrderItemType>
              <Material><xsl:value-of select="current-grouping-key()"/></Material>
              <RequestedQuantity><xsl:value-of select="sum(current-group()/number(quantity))"/></RequestedQuantity>
              <RequestedQuantityUnit>EA</RequestedQuantityUnit>
            </A_SalesOrderItemType>
          </xsl:for-each-group>
        </to_Item>
      </A_SalesOrderType>
    </A_SalesOrder>
  </xsl:template>
</xsl:stylesheet>
